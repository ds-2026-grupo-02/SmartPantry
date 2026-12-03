import { ComponentFixture, TestBed } from '@angular/core/testing';
import { LocalizationService } from '@abp/ng.core';
import { ToasterService } from '@abp/ng.theme.shared';
import { of, throwError } from 'rxjs';
import { describe, it, expect, beforeEach, afterEach, vi } from 'vitest';
import { CustomPersonalSettingsComponent } from './custom-personal-settings.component';
import { PerfilService } from '../proxy/perfil/perfil.service';
import { PerfilStateService } from './perfil-state.service';

describe('CustomPersonalSettingsComponent', () => {
  let component: CustomPersonalSettingsComponent;
  let fixture: ComponentFixture<CustomPersonalSettingsComponent>;
  let perfilServiceMock: any;
  let perfilStateMock: any;
  let toasterMock: any;
  let localizationMock: any;

  const perfilInicial = {
    name: 'Juan',
    surname: 'Pérez',
    email: 'juan@smartpantry.test',
    phoneNumber: '3434123456',
    fotoPerfil: null as string | null,
  };

  beforeEach(async () => {
    perfilServiceMock = {
      get: vi.fn().mockReturnValue(of({ ...perfilInicial })),
      actualizarFoto: vi.fn().mockReturnValue(of('data:image/png;base64,aGVsbG8=')),
      eliminarFoto: vi.fn().mockReturnValue(of(void 0)),
      actualizarPerfil: vi.fn().mockReturnValue(of({ ...perfilInicial })),
    };

    perfilStateMock = {
      setFotoPerfil: vi.fn(),
    };

    toasterMock = {
      success: vi.fn(),
      error: vi.fn(),
    };

    localizationMock = {
      instant: vi.fn((key: string) => key),
    };

    await TestBed.configureTestingModule({
      imports: [CustomPersonalSettingsComponent],
      providers: [
        { provide: PerfilService, useValue: perfilServiceMock },
        { provide: PerfilStateService, useValue: perfilStateMock },
        { provide: ToasterService, useValue: toasterMock },
        { provide: LocalizationService, useValue: localizationMock },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(CustomPersonalSettingsComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  afterEach(() => {
    vi.restoreAllMocks();
  });

  it('debería crearse y cargar los datos iniciales del perfil', () => {
    expect(component).toBeTruthy();
    expect(perfilServiceMock.get).toHaveBeenCalled();
    expect(component.form.value.name).toBe('Juan');
    expect(component.form.value.email).toBe('juan@smartpantry.test');
    expect(perfilStateMock.setFotoPerfil).toHaveBeenCalledWith(null);
  });

  it('debería rechazar archivos con formato no permitido (como image/svg+xml) y resetear input.value', () => {
    const svgFile = new File(['<svg></svg>'], 'avatar.svg', { type: 'image/svg+xml' });
    const input = document.createElement('input');
    input.type = 'file';
    Object.defineProperty(input, 'value', {
      writable: true,
      value: 'C:\\fakepath\\avatar.svg',
    });
    Object.defineProperty(input, 'files', {
      value: [svgFile],
    });

    component.onFileSelected({ target: input } as unknown as Event);

    expect(toasterMock.error).toHaveBeenCalled();
    expect(perfilServiceMock.actualizarFoto).not.toHaveBeenCalled();
    expect(input.value).toBe('');
  });

  it('debería rechazar imágenes mayores a 2 MB y resetear input.value', () => {
    const oversizedBytes = new Uint8Array(2 * 1024 * 1024 + 1);
    const largeFile = new File([oversizedBytes], 'grande.png', { type: 'image/png' });
    const input = document.createElement('input');
    input.type = 'file';
    Object.defineProperty(input, 'value', {
      writable: true,
      value: 'C:\\fakepath\\grande.png',
    });
    Object.defineProperty(input, 'files', {
      value: [largeFile],
    });

    component.onFileSelected({ target: input } as unknown as Event);

    expect(toasterMock.error).toHaveBeenCalled();
    expect(perfilServiceMock.actualizarFoto).not.toHaveBeenCalled();
    expect(input.value).toBe('');
  });

  it('debería subir una imagen válida (PNG/JPEG/WEBP <= 2 MB), actualizar estado y resetear input.value', () => {
    const validFile = new File(['fake-image-content'], 'foto.png', { type: 'image/png' });
    const dataUri = 'data:image/png;base64,ZmFrZS1pbWFnZS1jb250ZW50';

    const input = document.createElement('input');
    input.type = 'file';
    Object.defineProperty(input, 'value', {
      writable: true,
      value: 'C:\\fakepath\\foto.png',
    });
    Object.defineProperty(input, 'files', {
      value: [validFile],
    });

    const originalFileReader = globalThis.FileReader;
    class MockFileReader {
      result: string | ArrayBuffer | null = dataUri;
      onload: (() => void) | null = null;
      onerror: (() => void) | null = null;
      readAsDataURL(): void {
        this.onload?.();
      }
    }
    vi.stubGlobal('FileReader', MockFileReader);

    try {
      component.onFileSelected({ target: input } as unknown as Event);

      expect(perfilServiceMock.actualizarFoto).toHaveBeenCalledWith({ fotoBase64: dataUri });
      expect(component.fotoPerfil).toBe(dataUri);
      expect(perfilStateMock.setFotoPerfil).toHaveBeenCalledWith(dataUri);
      expect(toasterMock.success).toHaveBeenCalled();
      expect(input.value).toBe('');
    } finally {
      vi.stubGlobal('FileReader', originalFileReader);
    }
  });

  it('debería eliminar la foto y permitir volver a seleccionar el mismo archivo', () => {
    const validFile = new File(['fake-image-content'], 'foto.webp', { type: 'image/webp' });
    const dataUri = 'data:image/webp;base64,ZmFrZS1pbWFnZS1jb250ZW50';

    const originalFileReader = globalThis.FileReader;
    class MockFileReader {
      result: string | ArrayBuffer | null = dataUri;
      onload: (() => void) | null = null;
      onerror: (() => void) | null = null;
      readAsDataURL(): void {
        this.onload?.();
      }
    }
    vi.stubGlobal('FileReader', MockFileReader);

    const input = document.createElement('input');
    input.type = 'file';
    Object.defineProperty(input, 'value', {
      writable: true,
      value: 'C:\\fakepath\\foto.webp',
    });
    Object.defineProperty(input, 'files', {
      value: [validFile],
    });

    try {
      component.onFileSelected({ target: input } as unknown as Event);
      expect(component.fotoPerfil).toBe(dataUri);

      component.eliminarFoto();
      expect(perfilServiceMock.eliminarFoto).toHaveBeenCalled();
      expect(component.fotoPerfil).toBeNull();
      expect(perfilStateMock.setFotoPerfil).toHaveBeenCalledWith(null);

      // Volver a seleccionar exactamente el mismo archivo tras haberlo eliminado
      perfilServiceMock.actualizarFoto.mockClear();
      Object.defineProperty(input, 'value', {
        writable: true,
        value: 'C:\\fakepath\\foto.webp',
      });
      component.onFileSelected({ target: input } as unknown as Event);

      expect(perfilServiceMock.actualizarFoto).toHaveBeenCalledWith({ fotoBase64: dataUri });
      expect(component.fotoPerfil).toBe(dataUri);
    } finally {
      vi.stubGlobal('FileReader', originalFileReader);
    }
  });

  it('debería mostrar error si falla actualizarFoto en el servidor', () => {
    perfilServiceMock.actualizarFoto.mockReturnValueOnce(
      throwError(() => ({ error: { error: { message: 'La imagen no puede superar los 2 MB.' } } }))
    );

    const validFile = new File(['contenido'], 'foto.jpeg', { type: 'image/jpeg' });
    const input = document.createElement('input');
    input.type = 'file';
    Object.defineProperty(input, 'value', {
      writable: true,
      value: 'C:\\fakepath\\foto.jpeg',
    });
    Object.defineProperty(input, 'files', {
      value: [validFile],
    });

    const originalFileReader = globalThis.FileReader;
    class MockFileReader {
      result: string | ArrayBuffer | null = 'data:image/jpeg;base64,Y29udGVuaWRv';
      onload: (() => void) | null = null;
      onerror: (() => void) | null = null;
      readAsDataURL(): void {
        this.onload?.();
      }
    }
    vi.stubGlobal('FileReader', MockFileReader);

    try {
      component.onFileSelected({ target: input } as unknown as Event);
      expect(toasterMock.error).toHaveBeenCalledWith('La imagen no puede superar los 2 MB.');
      expect(input.value).toBe('');
    } finally {
      vi.stubGlobal('FileReader', originalFileReader);
    }
  });
});
