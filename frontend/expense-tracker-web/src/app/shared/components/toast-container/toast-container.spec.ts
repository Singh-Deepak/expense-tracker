import { TestBed } from '@angular/core/testing';
import { ToastService } from '../../../core/services/toast.service';
import { ToastContainer } from './toast-container';

describe('ToastContainer', () => {
  it('renders toasts from the service and lets the user dismiss them', async () => {
    const fixture = TestBed.createComponent(ToastContainer);
    const toasts = TestBed.inject(ToastService);
    const el = fixture.nativeElement as HTMLElement;

    toasts.success('Expense added.');
    toasts.error('Could not save.');
    await fixture.whenStable();

    expect(el.querySelectorAll('.toast').length).toBe(2);
    expect(el.querySelector('.text-bg-success')?.textContent).toContain('Expense added.');
    expect(el.querySelector('.text-bg-danger')?.textContent).toContain('Could not save.');

    el.querySelector<HTMLButtonElement>('.text-bg-success .btn-close')!.click();
    await fixture.whenStable();
    expect(el.querySelectorAll('.toast').length).toBe(1);
  });

  it('announces messages politely to screen readers', async () => {
    const fixture = TestBed.createComponent(ToastContainer);
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).querySelector('[aria-live]')?.getAttribute('aria-live')).toBe('polite');
  });
});
