import { Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ReportsService } from '../../services/reports.service';
import { PageReport } from '../../models';

@Component({
  selector: 'app-reports-pages',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './reports-pages.component.html',
  styleUrl: './reports-pages.component.css'
})
export class ReportsPagesComponent implements OnInit {
  pages: PageReport[] = [];
  isLoading: boolean = true;
  error: string = '';
  sortColumn: string = 'totalUsers';
  sortDirection: 'asc' | 'desc' = 'desc';

  constructor(private reportsService: ReportsService) {}

  ngOnInit(): void {
    this.loadPages();
  }

  loadPages(): void {
    this.isLoading = true;
    this.error = '';

    this.reportsService.getPages().subscribe({
      next: (data) => {
        this.pages = data;
        this.sortData();
        this.isLoading = false;
      },
      error: (error) => {
        this.error = error.error?.message || 'Failed to load page reports.';
        this.isLoading = false;
      }
    });
  }

  sortData(): void {
    this.pages.sort((a, b) => {
      let aVal: number;
      let bVal: number;

      switch (this.sortColumn) {
        case 'page':
          return this.sortDirection === 'asc'
            ? a.page.localeCompare(b.page)
            : b.page.localeCompare(a.page);
        case 'totalUsers':
          aVal = a.totalUsers;
          bVal = b.totalUsers;
          break;
        case 'totalSessions':
          aVal = a.totalSessions;
          bVal = b.totalSessions;
          break;
        case 'totalViews':
          aVal = a.totalViews;
          bVal = b.totalViews;
          break;
        case 'avgPerformance':
          aVal = a.avgPerformance;
          bVal = b.avgPerformance;
          break;
        default:
          return 0;
      }

      return this.sortDirection === 'asc' ? aVal - bVal : bVal - aVal;
    });
  }

  onSort(column: string): void {
    if (this.sortColumn === column) {
      this.sortDirection = this.sortDirection === 'asc' ? 'desc' : 'asc';
    } else {
      this.sortColumn = column;
      this.sortDirection = 'desc';
    }
    this.sortData();
  }

  formatNumber(value: number): string {
    return value.toLocaleString('en-US');
  }

  formatPercentage(value: number): string {
    return (value * 100).toFixed(2) + '%';
  }

  getSortIcon(column: string): string {
    if (this.sortColumn !== column) return '⇅';
    return this.sortDirection === 'asc' ? '↑' : '↓';
  }
}

