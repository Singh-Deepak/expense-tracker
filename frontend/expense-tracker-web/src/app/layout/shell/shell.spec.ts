import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { AuthService } from '../../core/services/auth.service';
import { Shell } from './shell';

@Component({ template: '<p>page</p>' })
class Page {}

const user = { id: '1', fullName: 'Jane Doe', email: 'jane@example.com', createdAt: '2026-01-01T00:00:00Z' };

describe('Shell', () => {
  const auth = { user: signal(user), logout: vi.fn() };
  const originalMatchMedia = window.matchMedia;
  let harness: RouterTestingHarness;
  let el: HTMLElement;

  // These tests cover the small-screen drawer, so the window is reported as narrower than the desktop breakpoint.
  beforeEach(async () => {
    window.matchMedia = vi.fn().mockReturnValue({ matches: false, addEventListener: () => undefined, removeEventListener: () => undefined });
    localStorage.removeItem('expense_tracker_sidebar_collapsed');
    auth.logout.mockReset();
    await TestBed.configureTestingModule({
      providers: [
        provideRouter([
          {
            path: '',
            component: Shell,
            children: [
              { path: 'dashboard', title: 'Dashboard', component: Page },
              { path: 'expenses', title: 'Expenses', component: Page },
            ],
          },
        ]),
        { provide: AuthService, useValue: auth },
      ],
    }).compileComponents();

    harness = await RouterTestingHarness.create('/dashboard');
    el = harness.routeNativeElement!.closest('app-shell') as HTMLElement ?? (harness.fixture.nativeElement as HTMLElement);
  });

  const sidebar = () => el.querySelector<HTMLElement>('#sidebar')!;
  const toggle = () => el.querySelector<HTMLButtonElement>('.menu-toggle')!;

  afterEach(() => {
    window.matchMedia = originalMatchMedia;
  });

  it('lists every navigation destination plus logout', () => {
    const labels = [...sidebar().querySelectorAll('nav a span.flex-grow-1')].map((s) => s.textContent?.trim());

    expect(labels).toEqual(['Dashboard', 'Expenses', 'Monthly Expenses', 'Summary', 'Categories', 'Settings']);
    expect(sidebar().textContent).toContain('Logout');
  });

  it('marks the current page as active for assistive technology', () => {
    const active = sidebar().querySelector('a.active')!;

    expect(active.textContent).toContain('Dashboard');
    expect(active.getAttribute('aria-current')).toBe('page');
  });

  it('shows the current page title in the top bar and updates it when navigating', async () => {
    expect(el.querySelector('.page-title')?.textContent).toContain('Dashboard');

    await harness.navigateByUrl('/expenses');
    harness.detectChanges();

    expect(el.querySelector('.page-title')?.textContent).toContain('Expenses');
    expect(sidebar().querySelector('a.active')?.textContent).toContain('Expenses');
  });

  it('opens and closes the sidebar drawer from the menu button', () => {
    expect(sidebar().classList).not.toContain('open');
    expect(toggle().getAttribute('aria-expanded')).toBe('false');

    toggle().click();
    harness.detectChanges();
    expect(sidebar().classList).toContain('open');
    expect(toggle().getAttribute('aria-expanded')).toBe('true');
    expect(el.querySelector('.backdrop')).not.toBeNull();

    el.querySelector<HTMLElement>('.backdrop')!.click();
    harness.detectChanges();
    expect(sidebar().classList).not.toContain('open');
  });

  it('closes the drawer on Escape and after navigating', async () => {
    toggle().click();
    harness.detectChanges();
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    harness.detectChanges();
    expect(sidebar().classList).not.toContain('open');

    toggle().click();
    harness.detectChanges();
    await harness.navigateByUrl('/expenses');
    harness.detectChanges();
    expect(sidebar().classList).not.toContain('open');
  });

  it('opens the user menu with name and email, and closes it on an outside click', () => {
    const userButton = el.querySelector<HTMLButtonElement>('button[aria-haspopup=menu]')!;
    userButton.click();
    harness.detectChanges();

    const menu = el.querySelector('.dropdown-menu')!;
    expect(menu.textContent).toContain('Jane Doe');
    expect(menu.textContent).toContain('jane@example.com');

    document.body.click();
    harness.detectChanges();
    expect(el.querySelector('.dropdown-menu')).toBeNull();
  });

  it('logs out from the sidebar and from the user menu', () => {
    [...sidebar().querySelectorAll('button')].find((b) => b.textContent?.includes('Logout'))!.click();
    expect(auth.logout).toHaveBeenCalledTimes(1);

    el.querySelector<HTMLButtonElement>('button[aria-haspopup=menu]')!.click();
    harness.detectChanges();
    [...el.querySelectorAll<HTMLButtonElement>('.dropdown-menu button')].find((b) => b.textContent?.includes('Logout'))!.click();
    expect(auth.logout).toHaveBeenCalledTimes(2);
  });

  it('moves focus to the main content from the skip link', () => {
    el.querySelector<HTMLAnchorElement>('a[href="#main"]')!.click();

    expect(document.activeElement?.id).toBe('main');
  });

  it('does not leave the router on a hash URL after using the skip link', () => {
    el.querySelector<HTMLAnchorElement>('a[href="#main"]')!.click();

    expect(TestBed.inject(Router).url).toBe('/dashboard');
  });
});
