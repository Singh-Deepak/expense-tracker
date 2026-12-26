import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { MonthlySummary, YearlySummary } from '../models/summary.models';

@Injectable({ providedIn: 'root' })
export class SummaryService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/summary`;

  getMonthly(year: number, month: number): Observable<MonthlySummary> {
    const params = new HttpParams().set('year', year).set('month', month);
    return this.http.get<MonthlySummary>(`${this.baseUrl}/monthly`, { params });
  }

  getYearly(year: number): Observable<YearlySummary> {
    const params = new HttpParams().set('year', year);
    return this.http.get<YearlySummary>(`${this.baseUrl}/yearly`, { params });
  }
}
