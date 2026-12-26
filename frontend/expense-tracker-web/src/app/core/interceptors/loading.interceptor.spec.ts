import { HttpClient, provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { LoadingService } from '../services/loading.service';
import { loadingInterceptor } from './loading.interceptor';

describe('loadingInterceptor', () => {
  let http: HttpClient;
  let controller: HttpTestingController;
  let loading: LoadingService;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(withInterceptors([loadingInterceptor])), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpClient);
    controller = TestBed.inject(HttpTestingController);
    loading = TestBed.inject(LoadingService);
  });

  it('is loading while a request is in flight and idle afterwards', () => {
    http.get('/a').subscribe();
    expect(loading.isLoading()).toBe(true);

    controller.expectOne('/a').flush({});

    expect(loading.isLoading()).toBe(false);
  });

  it('stays loading until every parallel request has finished', () => {
    http.get('/a').subscribe();
    http.get('/b').subscribe();

    controller.expectOne('/a').flush({});
    expect(loading.isLoading()).toBe(true);

    controller.expectOne('/b').flush({});
    expect(loading.isLoading()).toBe(false);
  });

  it('stops loading when a request fails', () => {
    http.get('/a').subscribe({ error: () => undefined });

    controller.expectOne('/a').flush({}, { status: 500, statusText: 'Server Error' });

    expect(loading.isLoading()).toBe(false);
  });

  it('stops loading when a request is cancelled', () => {
    const subscription = http.get('/a').subscribe();
    expect(loading.isLoading()).toBe(true);

    subscription.unsubscribe();

    expect(loading.isLoading()).toBe(false);
  });
});
