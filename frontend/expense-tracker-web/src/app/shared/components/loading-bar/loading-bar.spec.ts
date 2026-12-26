import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { loadingInterceptor } from '../../../core/interceptors/loading.interceptor';
import { SLOW_REQUEST_MS } from '../../../core/services/loading.service';
import { LoadingBar } from './loading-bar';

describe('LoadingBar', () => {
  it('appears while a request is running and disappears afterwards', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([loadingInterceptor])), provideHttpClientTesting()],
    });
    const fixture = TestBed.createComponent(LoadingBar);
    const el = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
    expect(el.querySelector('[role=progressbar]')).toBeNull();

    TestBed.inject(HttpClient).get('/x').subscribe();
    await fixture.whenStable();
    expect(el.querySelector('[role=progressbar]')).not.toBeNull();

    TestBed.inject(HttpTestingController).expectOne('/x').flush({});
    await fixture.whenStable();
    expect(el.querySelector('[role=progressbar]')).toBeNull();
  });

  describe('slow request notice', () => {
    afterEach(() => vi.useRealTimers());

    it('appears only after a request has been pending for a few seconds, and goes away when it finishes', () => {
      vi.useFakeTimers();
      TestBed.configureTestingModule({
        providers: [provideHttpClient(withInterceptors([loadingInterceptor])), provideHttpClientTesting()],
      });
      const fixture = TestBed.createComponent(LoadingBar);
      const el = fixture.nativeElement as HTMLElement;
      TestBed.inject(HttpClient).get('/slow').subscribe();

      vi.advanceTimersByTime(SLOW_REQUEST_MS - 1);
      fixture.detectChanges();
      expect(el.querySelector('[role=status]')).toBeNull();

      vi.advanceTimersByTime(1);
      fixture.detectChanges();
      expect(el.querySelector('[role=status]')?.textContent).toContain('Waking up the server');

      TestBed.inject(HttpTestingController).expectOne('/slow').flush({});
      fixture.detectChanges();
      expect(el.querySelector('[role=status]')).toBeNull();
    });

    it('never shows for requests that finish quickly', () => {
      vi.useFakeTimers();
      TestBed.configureTestingModule({
        providers: [provideHttpClient(withInterceptors([loadingInterceptor])), provideHttpClientTesting()],
      });
      const fixture = TestBed.createComponent(LoadingBar);
      TestBed.inject(HttpClient).get('/fast').subscribe();
      TestBed.inject(HttpTestingController).expectOne('/fast').flush({});

      vi.advanceTimersByTime(SLOW_REQUEST_MS * 2);
      fixture.detectChanges();

      expect((fixture.nativeElement as HTMLElement).querySelector('[role=status]')).toBeNull();
    });
  });
});
