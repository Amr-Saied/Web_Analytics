import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';
import { OverviewReport, PageReport } from '../models';

@Injectable({
  providedIn: 'root'
})
export class ReportsService {
  private readonly apiUrl = environment.apiUrl;

  constructor(private http: HttpClient) {}

  getOverview(): Observable<OverviewReport> {
    return this.http.get<OverviewReport>(`${this.apiUrl}/api/reports/overview`);
  }

  getPages(): Observable<PageReport[]> {
    return this.http.get<PageReport[]>(`${this.apiUrl}/api/reports/pages`);
  }
}

