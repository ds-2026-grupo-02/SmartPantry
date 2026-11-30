import { describe, expect, it } from 'vitest';
import type { ExternalProductDto, ProductoDto } from '../../proxy/productos/models';
import {
  ClaveCampoProducto,
  compararProductoConExterno,
  construirDtoActualizacionProducto,
  resultadoConservaNombreValido,
} from './comparador-producto';

describe('comparador-producto', () => {
  const productoBase: ProductoDto = {
    id: '11111111-1111-1111-1111-111111111111',
    codigoBarras: '7790895000997',
    nombreEs: 'Gaseosa Cola',
    nombreEn: 'Cola Soda',
    marca: 'Coca-Cola',
    cantidad: '354 mL',
    imagenUrl: 'https://images.openfoodfacts.org/coca.jpg',
    categorias: 'Bebidas, Gaseosas',
    ingredientes: 'Agua carbonatada, azúcar',
    alergenos: 'Sulfitos, Leche',
    nutriScore: 'E',
    nova: 4,
  };

  const externoBase: ExternalProductDto = {
    codigoBarras: '7790895000997',
    nombreEs: 'Gaseosa Cola',
    nombre: 'Cola Soda',
    marca: 'Coca-Cola',
    cantidad: '354 mL',
    imagenUrl: 'https://images.openfoodfacts.org/coca.jpg',
    categorias: 'Bebidas, Gaseosas',
    ingredientes: 'Agua carbonatada, azúcar',
    alergenos: 'Sulfitos, Leche',
    nutriScore: 'E',
    nova: 4,
  };

  it('no debe detectar diferencias cuando todos los campos coinciden (incluyendo formato/orden en listas y espacios)', () => {
    const externoConFormatoDistinto: ExternalProductDto = {
      ...externoBase,
      nombreEs: '  Gaseosa Cola  ',
      nombre: 'Cola Soda ',
      categorias: 'gaseosas, BEBIDAS, gaseosas',
      alergenos: ' leche , sulfitos ',
      nutriScore: ' e ',
    };

    const diferencias = compararProductoConExterno(productoBase, externoConFormatoDistinto);

    expect(diferencias).toEqual([]);
  });

  it('debe clasificar correctamente diferencias como nuevo, modificado y eliminado con su preselección', () => {
    const guardadoIncompleto: ProductoDto = {
      ...productoBase,
      marca: null, // nuevo en externo
      cantidad: '354 mL', // modificado en externo
      ingredientes: 'Agua, azúcar', // eliminado en externo (null)
      imagenUrl: 'https://old.example/img.jpg', // modificado + esImagen
    };

    const externoActualizado: ExternalProductDto = {
      ...externoBase,
      marca: 'Coca-Cola Argentina',
      cantidad: '500 mL',
      ingredientes: null,
      imagenUrl: 'https://new.example/img.jpg',
    };

    const diferencias = compararProductoConExterno(guardadoIncompleto, externoActualizado);

    expect(diferencias.map(d => d.clave)).toEqual([
      'marca',
      'cantidad',
      'imagenUrl',
      'ingredientes',
    ]);

    const marca = diferencias.find(d => d.clave === 'marca')!;
    expect(marca.tipo).toBe('nuevo');
    expect(marca.seleccionadoPorDefecto).toBe(true);
    expect(marca.valorActual).toBeNull();
    expect(marca.valorExterno).toBe('Coca-Cola Argentina');

    const cantidad = diferencias.find(d => d.clave === 'cantidad')!;
    expect(cantidad.tipo).toBe('modificado');
    expect(cantidad.seleccionadoPorDefecto).toBe(true);

    const imagen = diferencias.find(d => d.clave === 'imagenUrl')!;
    expect(imagen.tipo).toBe('modificado');
    expect(imagen.esImagen).toBe(true);

    const ingredientes = diferencias.find(d => d.clave === 'ingredientes')!;
    expect(ingredientes.tipo).toBe('eliminado');
    expect(ingredientes.seleccionadoPorDefecto).toBe(false);
    expect(ingredientes.valorActual).toBe('Agua, azúcar');
    expect(ingredientes.valorExterno).toBeNull();
  });

  it('debe comparar nombreEn del producto guardado contra nombre del producto externo', () => {
    const diferencias = compararProductoConExterno(productoBase, {
      ...externoBase,
      nombre: 'Classic Cola',
    });

    expect(diferencias).toHaveLength(1);
    expect(diferencias[0].clave).toBe('nombreEn');
    expect(diferencias[0].valorActual).toBe('Cola Soda');
    expect(diferencias[0].valorExterno).toBe('Classic Cola');
  });

  it('construirDtoActualizacionProducto debe aplicar solo los campos seleccionados y conservar el resto', () => {
    const externo: ExternalProductDto = {
      ...externoBase,
      nombreEs: 'Gaseosa Cola Original',
      marca: 'The Coca-Cola Company',
      cantidad: '500 mL',
      ingredientes: null,
      categorias: 'Bebidas sin alcohol, Gaseosas',
      nutriScore: 'd',
      nova: 3,
    };

    const seleccionados = new Set<ClaveCampoProducto>(['marca', 'nutriScore', 'categorias']);
    const dto = construirDtoActualizacionProducto(productoBase, externo, seleccionados);

    expect(dto.codigoBarras).toBe('7790895000997');
    expect(dto.nombreEs).toBe('Gaseosa Cola'); // no seleccionado -> se conserva
    expect(dto.cantidad).toBe('354 mL'); // no seleccionado -> se conserva
    expect(dto.ingredientes).toBe('Agua carbonatada, azúcar'); // no seleccionado -> se conserva
    expect(dto.nova).toBe(4); // no seleccionado -> se conserva
    expect(dto.marca).toBe('The Coca-Cola Company'); // seleccionado -> actualizado
    expect(dto.nutriScore).toBe('D'); // seleccionado -> normalizado
    expect(dto.categorias).toBe('Bebidas sin alcohol, Gaseosas'); // seleccionado -> actualizado
  });

  it('resultadoConservaNombreValido debe retornar false si la combinación deja ambos nombres vacíos', () => {
    const guardadoSoloEs: ProductoDto = {
      ...productoBase,
      nombreEs: 'Gaseosa Cola',
      nombreEn: null,
    };
    const externoSinNombres: ExternalProductDto = {
      ...externoBase,
      nombreEs: null,
      nombre: null,
    };

    expect(
      resultadoConservaNombreValido(
        guardadoSoloEs,
        externoSinNombres,
        new Set<ClaveCampoProducto>(['nombreEs'])
      )
    ).toBe(false);

    expect(
      resultadoConservaNombreValido(
        guardadoSoloEs,
        externoSinNombres,
        new Set<ClaveCampoProducto>(['marca'])
      )
    ).toBe(true);
  });

  it('resultadoConservaNombreValido debe retornar true si se limpia nombreEs pero queda nombreEn válido', () => {
    const externoSoloEn: ExternalProductDto = {
      ...externoBase,
      nombreEs: null,
      nombre: 'Cola Soda',
    };

    expect(
      resultadoConservaNombreValido(
        productoBase,
        externoSoloEn,
        new Set<ClaveCampoProducto>(['nombreEs'])
      )
    ).toBe(true);
  });
});
