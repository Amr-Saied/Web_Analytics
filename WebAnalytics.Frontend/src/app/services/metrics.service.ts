import { Injectable } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../environments/environment';
import { MetricsSummary } from '../models';

@Injectable({
  providedIn: 'root'
})
export class MetricsService {
  private readonly apiUrl = environment.apiUrl;

  constructor(private http: HttpClient) {}

  getMetrics(): Observable<MetricsSummary> {
    return this.http.get<MetricsSummary>(`${this.apiUrl}/api/metrics`);
  }
}

