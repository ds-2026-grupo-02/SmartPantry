import { authGuard, permissionGuard } from '@abp/ng.core';
import { Routes } from '@angular/router';

export const APP_ROUTES: Routes = [
  {
    path: '',
    pathMatch: 'full',
    loadComponent: () => import('./home/home.component').then(c => c.HomeComponent),
  },
  {
    path: 'account',
    loadChildren: () => import('@abp/ng.account').then(c => c.createRoutes()),
  },
  {
    path: 'identity',
    loadChildren: () => import('@abp/ng.identity').then(c => c.createRoutes()),
  },
  {
    path: 'tenant-management',
    loadChildren: () => import('@abp/ng.tenant-management').then(c => c.createRoutes()),
  },
  {
    path: 'setting-management',
    loadChildren: () => import('@abp/ng.setting-management').then(c => c.createRoutes()),
  },
  {
    path: 'pantry',
    loadComponent: () => import('./pantry/pantry.component').then(m => m.PantryComponent),
    canActivate: [authGuard],
  },
  {
    path: 'search',
    loadComponent: () =>
      import('./search/product-search.component').then(c => c.ProductSearchComponent),
    canActivate: [authGuard],
  },
  {
    path: 'preferences',
    loadComponent: () => import('./preferences/preferences.component').then(m => m.PreferencesComponent),
    canActivate: [authGuard],
  },
  {
    path: 'alerts',
    loadComponent: () => import('./alertas/alerts.component').then(c => c.AlertsComponent),
    canActivate: [authGuard],
  },
  {
    path: 'products/external/:codigoBarras',
    loadComponent: () =>
      import('./productos/detalle-producto/detalle-producto.component').then(
        c => c.DetalleProductoComponent
      ),
    canActivate: [authGuard],
  },
  {
    path: 'products/:id',
    loadComponent: () =>
      import('./productos/detalle-producto/detalle-producto.component').then(
        c => c.DetalleProductoComponent
      ),
    canActivate: [authGuard],
  },
  {
    path: 'admin/metrics',
    loadComponent: () =>
      import('./admin-metrics/admin-metrics.component').then(c => c.AdminMetricsComponent),
    canActivate: [authGuard, permissionGuard],
    data: { requiredPolicy: 'SmartPantry.Metricas.CatalogoExterno' },
  },
];
