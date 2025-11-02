import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ReportsService } from '../../services/reports.service';
import { OverviewReport } from '../../models';

@Component({
  selector: 'app-reports-overview',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './reports-overview.component.html',
  styleUrl: './reports-overview.component.css'
})
export class ReportsOverviewComponent implements OnInit {
  report: OverviewReport | null = null;
  isLoading: boolean = true;
  error: string = '';

  constructor(private reportsService: ReportsService) {}

  ngOnInit(): void {
    this.loadOverview();
  }

  loadOverview(): void {
    this.isLoading = true;
    this.error = '';

    this.reportsService.getOverview().subscribe({
      next: (data) => {
        this.report = data;
        this.isLoading = false;
      },
      error: (error) => {
        this.error = error.error?.message || 'Failed to load overview report.';
        this.isLoading = false;
      }
    });
  }

  formatNumber(value: number): string {
    return value.toLocaleString('en-US');
  }

  formatPercentage(value: number): string {
    return (value * 100).toFixed(2) + '%';
  }
}

