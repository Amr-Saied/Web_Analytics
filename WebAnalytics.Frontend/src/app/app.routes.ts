import { Routes } from '@angular/router';
import { authGuard } from './guards/auth.guard';

export const routes: Routes = [
  { path: '', redirectTo: '/reports/overview', pathMatch: 'full' },
  { 
    path: 'login', 
    loadComponent: () => import('./components/login/login.component').then(m => m.LoginComponent)
  },
  { 
    path: 'register', 
    loadComponent: () => import('./components/register/register.component').then(m => m.RegisterComponent)
  },
  { 
    path: 'reports', 
    canActivate: [authGuard],
    children: [
      { 
        path: 'overview', 
        loadComponent: () => import('./components/reports-overview/reports-overview.component').then(m => m.ReportsOverviewComponent)
      },
      { 
        path: 'pages', 
        loadComponent: () => import('./components/reports-pages/reports-pages.component').then(m => m.ReportsPagesComponent)
      }
    ]
  },
  { 
    path: 'metrics', 
    loadComponent: () => import('./components/metrics-dashboard/metrics-dashboard.component').then(m => m.MetricsDashboardComponent),
    canActivate: [authGuard]
  },
  { path: '**', redirectTo: '/reports/overview' }
];
