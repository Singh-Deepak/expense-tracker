import { TestBed } from '@angular/core/testing';
import { ToastService } from './toast.service';

describe('ToastService', () => {
  let service: ToastService;

  beforeEach(() => {
    vi.useFakeTimers();
    service = TestBed.inject(ToastService);
  });

  afterEach(() => vi.useRealTimers());

  it('adds toasts with the matching type', () => {
    service.success('Saved');
    service.error('Failed');
    service.info('FYI');

    expect(service.toasts().map((t) => [t.type, t.message])).toEqual([
      ['success', 'Saved'],
      ['danger', 'Failed'],
      ['info', 'FYI'],
    ]);
  });

  it('does not show the same message twice at once', () => {
    service.error('Server problem');
    service.error('Server problem');

    expect(service.toasts().length).toBe(1);
  });

  it('removes a toast when dismissed', () => {
    service.success('Saved');

    service.dismiss(service.toasts()[0].id);

    expect(service.toasts()).toEqual([]);
  });

  it('dismisses toasts automatically after a few seconds', () => {
    service.success('Saved');

    vi.advanceTimersByTime(5001);

    expect(service.toasts()).toEqual([]);
  });

  it('allows the same message again after it was dismissed', () => {
    service.error('Server problem');
    vi.advanceTimersByTime(5001);

    service.error('Server problem');

    expect(service.toasts().length).toBe(1);
  });
});
