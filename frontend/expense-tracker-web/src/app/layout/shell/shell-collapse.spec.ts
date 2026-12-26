import { Component, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { AuthService } from '../../core/services/auth.service';
import { Shell } from './shell';

@Component({ template: '<p>page</p>' })
class Page {}

const STORAGE_KEY = 'expense_tracker_sidebar_collapsed';
const user = { id: '1', fullName: 'Jane Doe', email: 'jane@example.com', createdAt: '2026-01-01T00:00:00Z' };

// The test DOM has no real viewport, so we fake the "is this a desktop-width window?" media query.
function fakeViewport(isDesktop: boolean) {
  const listeners = new Set<(event: { matches: boolean }) => void>();
  window.matchMedia = vi.fn().mockReturnValue({
    matches: isDesktop,
    addEventListener: (_: string, listener: (event: { matches: boolean }) => void) => listeners.add(listener),
    removeEventListener: (_: string, listener: (event: { matches: boolean }) => void) => listeners.delete(listener),
  });
  return (matches: boolean) => listeners.forEach((listener) => listener({ matches }));
}

describe('Shell sidebar collapse', () => {
  const originalMatchMedia = window.matchMedia;
  let harness: RouterTestingHarness;
  let host: HTMLElement;

  async function create(isDesktop: boolean) {
    const resize = fakeViewport(isDesktop);
    await TestBed.configureTestingModule({
      providers: [
        provideRouter([{ path: '', component: Shell, children: [{ path: 'dashboard', title: 'Dashboard', component: Page }] }]),
        { provide: AuthService, useValue: { user: signal(user), logout: vi.fn() } },
      ],
    }).compileComponents();
    harness = await RouterTestingHarness.create('/dashboard');
    host = harness.fixture.nativeElement.querySelector('app-shell') ?? harness.routeNativeElement!.closest('app-shell')!;
    return resize;
  }

  const toggle = () => host.querySelector<HTMLButtonElement>('.menu-toggle')!;
  const sidebar = () => host.querySelector<HTMLElement>('#sidebar')!;

  beforeEach(() => localStorage.removeItem(STORAGE_KEY));

  afterEach(() => {
    localStorage.removeItem(STORAGE_KEY);
    window.matchMedia = originalMatchMedia;
  });

  it('starts expanded on a desktop and offers to hide the navigation', async () => {
    await create(true);

    expect(host.classList).not.toContain('sidebar-collapsed');
    expect(toggle().getAttribute('aria-label')).toBe('Hide navigation');
    expect(toggle().getAttribute('aria-expanded')).toBe('true');
  });

  it('collapses and expands the sidebar from the menu button on a desktop', async () => {
    await create(true);

    toggle().click();
    harness.detectChanges();
    expect(host.classList).toContain('sidebar-collapsed');
    expect(toggle().getAttribute('aria-label')).toBe('Show navigation');
    expect(toggle().getAttribute('aria-expanded')).toBe('false');

    toggle().click();
    harness.detectChanges();
    expect(host.classList).not.toContain('sidebar-collapsed');
    expect(toggle().getAttribute('aria-expanded')).toBe('true');
  });

  it('remembers the choice for the next visit', async () => {
    await create(true);
    toggle().click();
    harness.detectChanges();
    expect(localStorage.getItem(STORAGE_KEY)).toBe('true');

    TestBed.resetTestingModule();
    await create(true);

    expect(host.classList).toContain('sidebar-collapsed');
  });

  it('keeps the sidebar collapsed while navigating on a desktop', async () => {
    await create(true);
    toggle().click();
    harness.detectChanges();

    await harness.navigateByUrl('/dashboard');
    harness.detectChanges();

    expect(host.classList).toContain('sidebar-collapsed');
  });

  it('opens the drawer instead of collapsing on a small screen, without touching the saved choice', async () => {
    await create(false);

    toggle().click();
    harness.detectChanges();

    expect(sidebar().classList).toContain('open');
    expect(host.classList).not.toContain('sidebar-collapsed');
    expect(toggle().getAttribute('aria-label')).toBe('Hide navigation');
    expect(localStorage.getItem(STORAGE_KEY)).toBeNull();
  });

  it('switches behaviour when the window is resized across the breakpoint', async () => {
    const resize = await create(false);
    expect(toggle().getAttribute('aria-expanded')).toBe('false'); // mobile: drawer closed

    resize(true);
    harness.detectChanges();

    expect(toggle().getAttribute('aria-expanded')).toBe('true'); // desktop: sidebar visible
  });

  it('works when the browser blocks local storage', async () => {
    vi.spyOn(Storage.prototype, 'getItem').mockImplementation(() => {
      throw new Error('blocked');
    });
    vi.spyOn(Storage.prototype, 'setItem').mockImplementation(() => {
      throw new Error('blocked');
    });
    try {
      await create(true);

      toggle().click();
      harness.detectChanges();

      expect(host.classList).toContain('sidebar-collapsed');
    } finally {
      vi.restoreAllMocks();
    }
  });
});
