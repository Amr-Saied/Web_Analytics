import { Component, OnInit, OnDestroy } from '@angular/core';
import { CommonModule } from '@angular/common';
import { MetricsService } from '../../services/metrics.service';
import { MetricsSummary } from '../../models';
import { interval, Subscription } from 'rxjs';
import { switchMap } from 'rxjs/operators';

@Component({
  selector: 'app-metrics-dashboard',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './metrics-dashboard.component.html',
  styleUrl: './metrics-dashboard.component.css'
})
export class MetricsDashboardComponent implements OnInit, OnDestroy {
  metrics: MetricsSummary | null = null;
  isLoading: boolean = true;
  error: string = '';
  private refreshSubscription?: Subscription;
  private readonly refreshInterval = 30000; // 30 seconds

  constructor(private metricsService: MetricsService) {}

  ngOnInit(): void {
    this.loadMetrics();
    // Auto-refresh every 30 seconds
    this.refreshSubscription = interval(this.refreshInterval)
      .pipe(switchMap(() => this.metricsService.getMetrics()))
      .subscribe({
        next: (data) => {
          this.metrics = data;
          this.error = '';
        },
        error: (error) => {
          // Silent error on refresh to avoid disrupting user experience
          console.error('Failed to refresh metrics:', error);
        }
      });
  }

  ngOnDestroy(): void {
    if (this.refreshSubscription) {
      this.refreshSubscription.unsubscribe();
    }
  }

  loadMetrics(): void {
    this.isLoading = true;
    this.error = '';

    this.metricsService.getMetrics().subscribe({
      next: (data) => {
        this.metrics = data;
        this.isLoading = false;
      },
      error: (error) => {
        this.error = error.error?.message || 'Failed to load metrics.';
        this.isLoading = false;
      }
    });
  }

  formatNumber(value: number): string {
    return value.toLocaleString('en-US');
  }

  formatDuration(ms: number): string {
    if (ms < 1) return ms.toFixed(3) + ' ms';
    if (ms < 1000) return ms.toFixed(2) + ' ms';
    return (ms / 1000).toFixed(2) + ' s';
  }

  getTimestamp(): string {
    if (!this.metrics?.timestamp) return '';
    const date = new Date(this.metrics.timestamp);
    return date.toLocaleString('en-US');
  }
}

