import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import { SummaryService } from './summary.service';

describe('SummaryService', () => {
  let service: SummaryService;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(SummaryService);
    http = TestBed.inject(HttpTestingController);
  });

  it('requests the monthly summary with year and month', () => {
    service.getMonthly(2026, 12).subscribe();

    const req = http.expectOne((r) => r.url === `${environment.apiUrl}/summary/monthly`);
    expect(req.request.params.get('year')).toBe('2026');
    expect(req.request.params.get('month')).toBe('12');
    req.flush({});
  });

  it('requests the yearly summary with the year only', () => {
    service.getYearly(2026).subscribe();

    const req = http.expectOne((r) => r.url === `${environment.apiUrl}/summary/yearly`);
    expect(req.request.params.keys()).toEqual(['year']);
    expect(req.request.params.get('year')).toBe('2026');
    req.flush({});
  });
});
