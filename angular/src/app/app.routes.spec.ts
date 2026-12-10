import { authGuard, permissionGuard } from '@abp/ng.core';
import { describe, it, expect } from 'vitest';

import { APP_ROUTES } from './app.routes';

describe('APP_ROUTES', () => {
  const buscarRuta = (path: string) => APP_ROUTES.find(r => r.path === path);

  describe('ruta de métricas de integración (solo administradores)', () => {
    const ruta = buscarRuta('admin/metrics');

    it('debería existir', () => {
      expect(ruta).toBeDefined();
    });

    it('debería estar protegida con authGuard y permissionGuard', () => {
      expect(ruta?.canActivate).toEqual([authGuard, permissionGuard]);
    });

    it('debería exigir el permiso de métricas del catálogo externo', () => {
      expect(ruta?.data?.['requiredPolicy']).toBe('SmartPantry.Metricas.CatalogoExterno');
    });
  });

  describe('rutas privadas y de búsqueda protegidas', () => {
    it.each([
      'search',
      'pantry',
      'preferences',
      'alerts',
      'products/:id',
      'products/external/:codigoBarras',
    ])('la ruta %s debería mantener authGuard', path => {
      expect(buscarRuta(path)?.canActivate).toContain(authGuard);
    });
  });
});
