import { Routes } from '@angular/router';
import { authGuard, guestGuard } from './core/auth/auth.guard';
import { FleetWorkspaceComponent } from './core/layout/fleet-workspace.component';

export const routes: Routes = [
  {
    path: 'login',
    loadComponent: () => import('./features/auth/login.component').then((m) => m.LoginComponent),
    canActivate: [guestGuard],
  },
  {
    path: 'register',
    loadComponent: () =>
      import('./features/auth/registration.component').then((m) => m.RegistrationComponent),
    canActivate: [guestGuard],
  },
  {
    path: '',
    component: FleetWorkspaceComponent,
    canActivate: [authGuard],
    children: [
      {
        path: 'dashboard',
        loadComponent: () =>
          import('./features/dashboard/fleet-dashboard.component').then(
            (m) => m.FleetDashboardComponent,
          ),
      },
      {
        path: 'vehicles',
        loadComponent: () =>
          import('./features/vehicles/vehicle-management.component').then(
            (m) => m.VehicleManagementComponent,
          ),
      },
      {
        path: 'drivers',
        loadComponent: () =>
          import('./features/drivers/driver-management.component').then(
            (m) => m.DriverManagementComponent,
          ),
      },
      {
        path: 'trips',
        loadComponent: () =>
          import('./features/trips/trip-management.component').then(
            (m) => m.TripManagementComponent,
          ),
      },
      {
        path: 'fuel',
        loadComponent: () =>
          import('./features/fuel/fuel-management.component').then(
            (m) => m.FuelManagementComponent,
          ),
      },
      {
        path: 'maintenance',
        loadComponent: () =>
          import('./features/maintenance/maintenance-management.component').then(
            (m) => m.MaintenanceManagementComponent,
          ),
      },
      {
        path: 'documents',
        loadComponent: () =>
          import('./features/documents/vehicle-documents.component').then(
            (m) => m.VehicleDocumentsComponent,
          ),
      },
      {
        path: 'inspections',
        loadComponent: () =>
          import('./features/inspections/inspection-management.component').then(
            (m) => m.InspectionManagementComponent,
          ),
      },
      {
        path: 'incidents',
        loadComponent: () =>
          import('./features/incidents/incident-management.component').then(
            (m) => m.IncidentManagementComponent,
          ),
      },
      {
        path: 'reports',
        loadComponent: () =>
          import('./features/reports/fleet-reports.component').then((m) => m.FleetReportsComponent),
      },
      {
        path: 'finance',
        loadComponent: () =>
          import('./features/finance/finance-management.component').then(
            (m) => m.FinanceManagementComponent,
          ),
      },
      {
        path: 'notifications',
        loadComponent: () =>
          import('./features/notifications/notifications.component').then(
            (m) => m.NotificationsComponent,
          ),
      },
      {
        path: 'audit-logs',
        loadComponent: () =>
          import('./features/audit/audit-logs.component').then((m) => m.AuditLogsComponent),
      },
      { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
    ],
  },
  { path: '', pathMatch: 'full', redirectTo: 'dashboard' },
  { path: '**', redirectTo: 'dashboard' },
];
