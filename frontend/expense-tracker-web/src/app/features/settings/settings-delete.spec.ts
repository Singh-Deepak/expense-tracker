import { provideHttpClient } from '@angular/common/http';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { AuthService } from '../../core/services/auth.service';
import { ToastService } from '../../core/services/toast.service';
import { Settings } from './settings';

describe('Settings page: data and account deletion', () => {
  let deleteAccount: ReturnType<typeof vi.fn>;
  let toasts: { success: ReturnType<typeof vi.fn>; error: ReturnType<typeof vi.fn> };

  function setup(result = of(undefined as void)) {
    deleteAccount = vi.fn().mockReturnValue(result);
    toasts = { success: vi.fn(), error: vi.fn() };
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        { provide: ToastService, useValue: toasts },
        { provide: AuthService, useValue: { user: signal({ id: '1', fullName: 'Jane', email: 'j@x.com', createdAt: '2026-01-15T00:00:00Z' }), logout: vi.fn(), deleteAccount } },
      ],
    });
    return TestBed.createComponent(Settings);
  }

  const deleteButton = (el: HTMLElement) =>
    Array.from(el.querySelectorAll<HTMLButtonElement>('button')).find((b) => b.textContent?.includes('Delete account'))!;
  const dialog = (el: HTMLElement) => el.querySelector('app-confirm-dialog');
  const dialogButton = (el: HTMLElement, text: string) =>
    Array.from(el.querySelectorAll<HTMLButtonElement>('app-confirm-dialog button')).find((b) => b.textContent?.includes(text))!;

  it('offers to export everything', async () => {
    const fixture = setup();
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelector('app-export-menu')?.textContent).toContain('Export everything');
  });

  it('asks for confirmation first and deletes nothing until the user confirms', async () => {
    const fixture = setup();
    const el = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
    expect(dialog(el)).toBeNull();

    deleteButton(el).click();
    await fixture.whenStable();

    expect(dialog(el)).not.toBeNull();
    expect(deleteAccount).not.toHaveBeenCalled();
  });

  it('cancelling closes the dialog without deleting', async () => {
    const fixture = setup();
    const el = fixture.nativeElement as HTMLElement;
    deleteButton(el).click();
    await fixture.whenStable();

    dialogButton(el, 'Cancel').click();
    await fixture.whenStable();

    expect(dialog(el)).toBeNull();
    expect(deleteAccount).not.toHaveBeenCalled();
  });

  it('confirming deletes the account', async () => {
    const fixture = setup();
    const el = fixture.nativeElement as HTMLElement;
    deleteButton(el).click();
    await fixture.whenStable();

    dialogButton(el, 'Delete everything').click();
    await fixture.whenStable();

    expect(deleteAccount).toHaveBeenCalledTimes(1);
  });

  it('shows an error and closes the dialog when deleting fails', async () => {
    const fixture = setup(throwError(() => new Error('boom')));
    const el = fixture.nativeElement as HTMLElement;
    deleteButton(el).click();
    await fixture.whenStable();

    dialogButton(el, 'Delete everything').click();
    await fixture.whenStable();

    expect(toasts.error).toHaveBeenCalled();
    expect(dialog(el)).toBeNull();
  });
});
