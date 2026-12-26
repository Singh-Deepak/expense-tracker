import { Component, computed, DestroyRef, ElementRef, inject, signal, viewChild } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { NavigationEnd, Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { filter, map } from 'rxjs';
import { AuthService } from '../../core/services/auth.service';
import { AppLogo } from '../../shared/components/logo/logo';
import { Icon, IconName } from '../../shared/components/icon/icon';

interface NavItem {
  label: string;
  path: string;
  icon: IconName;
  badge?: string;
}

const COLLAPSED_KEY = 'expense_tracker_sidebar_collapsed';
// Must match the breakpoint in shell.scss: at this width and above the sidebar sits beside the content.
const DESKTOP_QUERY = '(min-width: 992px)';

// Layout for all logged-in pages: top bar, sidebar and the page content.
// Large screens: the sidebar can be collapsed (remembered between visits). Small screens: it is a slide-in drawer.
@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, Icon, AppLogo],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
  host: {
    '[class.sidebar-collapsed]': 'collapsed()',
    '(document:keydown.escape)': 'closeAll()',
    '(document:click)': 'onDocumentClick($event)',
  },
})
export class Shell {
  private readonly router = inject(Router);

  protected readonly auth = inject(AuthService);

  protected readonly navItems: NavItem[] = [
    { label: 'Dashboard', path: '/dashboard', icon: 'dashboard' },
    { label: 'Expenses', path: '/expenses', icon: 'expenses' },
    { label: 'Monthly Expenses', path: '/monthly', icon: 'calendar' },
    { label: 'Summary', path: '/summary', icon: 'summary' },
    { label: 'Categories', path: '/categories', icon: 'tag' },
    { label: 'Settings', path: '/settings', icon: 'settings' },
  ];

  // Two independent states: the desktop sidebar can be collapsed, the mobile drawer can be open.
  protected readonly collapsed = signal(readCollapsed());
  protected readonly sidebarOpen = signal(false);
  protected readonly menuOpen = signal(false);
  protected readonly isDesktop = signal(false);

  // What the menu button reports to assistive technology, whichever layout is active.
  protected readonly navigationVisible = computed(() => (this.isDesktop() ? !this.collapsed() : this.sidebarOpen()));

  private readonly userMenu = viewChild.required<ElementRef<HTMLElement>>('userMenu');
  private readonly main = viewChild.required<ElementRef<HTMLElement>>('main');

  // The title comes from the `title` of the deepest active route, so each page names itself in app.routes.ts.
  protected readonly pageTitle = toSignal(
    this.router.events.pipe(
      filter((event) => event instanceof NavigationEnd),
      map(() => this.currentTitle()),
    ),
    { initialValue: this.currentTitle() },
  );

  constructor() {
    // Navigating closes the drawer and the user menu (the desktop collapsed state is left alone).
    this.router.events
      .pipe(filter((event) => event instanceof NavigationEnd), takeUntilDestroyed())
      .subscribe(() => this.closeAll());

    this.trackDesktopLayout();
  }

  protected toggleSidebar(): void {
    if (this.isDesktop()) {
      this.collapsed.update((value) => !value);
      writeCollapsed(this.collapsed());
    } else {
      this.sidebarOpen.update((open) => !open);
    }
  }

  protected toggleMenu(): void {
    this.menuOpen.update((open) => !open);
  }

  protected closeAll(): void {
    this.sidebarOpen.set(false);
    this.menuOpen.set(false);
  }

  protected onDocumentClick(event: Event): void {
    if (this.menuOpen() && !this.userMenu().nativeElement.contains(event.target as Node)) {
      this.menuOpen.set(false);
    }
  }

  // Lets keyboard users jump past the navigation straight to the page content.
  protected skipToContent(event: Event): void {
    event.preventDefault();
    this.main().nativeElement.focus();
  }

  protected logout(): void {
    this.auth.logout();
  }

  private currentTitle(): string {
    let route = this.router.routerState.snapshot.root;
    while (route.firstChild) {
      route = route.firstChild;
    }
    return route.title ?? '';
  }

  // Keeps `isDesktop` in step with the window width, so the menu button knows which behaviour to use.
  private trackDesktopLayout(): void {
    const query = typeof window.matchMedia === 'function' ? window.matchMedia(DESKTOP_QUERY) : null;
    if (!query) {
      return;
    }
    this.isDesktop.set(query.matches);

    const onChange = (event: { matches: boolean }) => this.isDesktop.set(event.matches);
    query.addEventListener('change', onChange);
    inject(DestroyRef).onDestroy(() => query.removeEventListener('change', onChange));
  }
}

function readCollapsed(): boolean {
  try {
    return localStorage.getItem(COLLAPSED_KEY) === 'true';
  } catch {
    return false; // storage can be unavailable (private mode, blocked cookies)
  }
}

function writeCollapsed(value: boolean): void {
  try {
    localStorage.setItem(COLLAPSED_KEY, String(value));
  } catch {
    // The choice simply is not remembered.
  }
}
