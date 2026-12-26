import { computed, Injectable, signal } from '@angular/core';

// A request pending this long on a free-tier host usually means the server is waking up from sleep.
export const SLOW_REQUEST_MS = 4000;

// Counts requests in flight. The loading interceptor feeds it; the top progress bar reads it.
@Injectable({ providedIn: 'root' })
export class LoadingService {
  private readonly pending = signal(0);
  private readonly slow = signal(false);
  private slowTimer?: ReturnType<typeof setTimeout>;

  readonly isLoading = computed(() => this.pending() > 0);
  // True when something has been loading continuously for SLOW_REQUEST_MS.
  readonly isSlow = this.slow.asReadonly();

  start(): void {
    if (this.pending() === 0) {
      this.slowTimer = setTimeout(() => this.slow.set(true), SLOW_REQUEST_MS);
    }
    this.pending.update((n) => n + 1);
  }

  stop(): void {
    this.pending.update((n) => Math.max(0, n - 1));
    if (this.pending() === 0) {
      clearTimeout(this.slowTimer);
      this.slow.set(false);
    }
  }
}
