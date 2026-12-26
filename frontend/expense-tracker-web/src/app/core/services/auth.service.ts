import { HttpClient } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, tap } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuthResponse, LoginRequest, RegisterRequest, UserProfile } from '../models/auth.models';
import { CategoryService } from './category.service';

const STORAGE_KEY = 'expense_tracker_session';

interface Session {
  token: string;
  expiresAtUtc: string;
  user: UserProfile;
}

const isText = (value: unknown): value is string => typeof value === 'string' && value.length > 0;

function isSession(value: unknown): value is Session {
  if (typeof value !== 'object' || value === null) return false;
  const { token, expiresAtUtc, user } = value as Record<string, unknown>;
  if (!isText(token) || !isText(expiresAtUtc) || Number.isNaN(Date.parse(expiresAtUtc))) return false;
  if (typeof user !== 'object' || user === null) return false;
  const { id, fullName, email } = user as Record<string, unknown>;
  return isText(id) && isText(fullName) && isText(email);
}

@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);
  private readonly categories = inject(CategoryService);
  private readonly baseUrl = `${environment.apiUrl}/auth`;

  private readonly session = signal<Session | null>(null);
  private expiryTimer?: ReturnType<typeof setTimeout>;

  readonly user = computed(() => this.session()?.user ?? null);
  readonly token = computed(() => this.session()?.token ?? null);
  readonly isLoggedIn = computed(() => this.session() !== null);

  constructor() {
    this.restoreSession();
  }

  login(request: LoginRequest): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${this.baseUrl}/login`, request).pipe(tap((r) => this.startSession(r)));
  }

  register(request: RegisterRequest): Observable<AuthResponse> {
    return this.http.post<AuthResponse>(`${this.baseUrl}/register`, request).pipe(tap((r) => this.startSession(r)));
  }

  loadProfile(): Observable<UserProfile> {
    return this.http.get<UserProfile>(`${this.baseUrl}/me`);
  }

  logout(options?: { sessionExpired?: boolean; accountDeleted?: boolean }): void {
    this.endSession();
    void this.router.navigate(['/login'], {
      queryParams: options?.sessionExpired ? { sessionExpired: true } : options?.accountDeleted ? { accountDeleted: true } : undefined,
    });
  }

  // Permanently deletes the account and all its data on the server, then signs out locally.
  deleteAccount(): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/me`).pipe(tap(() => this.logout({ accountDeleted: true })));
  }

  // Guards call this at navigation time, so an expired token is rejected even if the timer has not fired.
  hasValidSession(): boolean {
    const session = this.session();
    if (!session) {
      return false;
    }
    if (Date.parse(session.expiresAtUtc) <= Date.now()) {
      this.endSession();
      return false;
    }
    return true;
  }

  private startSession(response: AuthResponse): void {
    const session: Session = { token: response.token, expiresAtUtc: response.expiresAtUtc, user: response.user };
    localStorage.setItem(STORAGE_KEY, JSON.stringify(session));
    this.categories.reset(); // never carry a previous user's categories into a new session
    this.session.set(session);
    this.scheduleExpiry(session.expiresAtUtc);
  }

  private endSession(): void {
    clearTimeout(this.expiryTimer);
    localStorage.removeItem(STORAGE_KEY);
    this.categories.reset();
    this.session.set(null);
  }

  private restoreSession(): void {
    const raw = localStorage.getItem(STORAGE_KEY);
    if (!raw) {
      return;
    }
    try {
      const stored: unknown = JSON.parse(raw);
      // Anything in storage can be edited or corrupted, so check its shape before trusting it.
      if (isSession(stored) && Date.parse(stored.expiresAtUtc) > Date.now()) {
        this.session.set(stored);
        this.scheduleExpiry(stored.expiresAtUtc);
      } else {
        localStorage.removeItem(STORAGE_KEY);
      }
    } catch {
      localStorage.removeItem(STORAGE_KEY);
    }
  }

  // Logs the user out automatically at expiry instead of waiting for the first failing request.
  private scheduleExpiry(expiresAtUtc: string): void {
    clearTimeout(this.expiryTimer);
    const msLeft = Date.parse(expiresAtUtc) - Date.now();
    this.expiryTimer = setTimeout(() => this.logout({ sessionExpired: true }), Math.min(msLeft, 2_147_483_647));
  }
}
