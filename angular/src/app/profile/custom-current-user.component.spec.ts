import { ComponentFixture, TestBed } from '@angular/core/testing';
import { CustomCurrentUserComponent } from './custom-current-user.component';
import { AuthService, ConfigStateService } from '@abp/ng.core';
import { PerfilService } from '../proxy/perfil/perfil.service';
import { PerfilStateService } from './perfil-state.service';
import { provideRouter } from '@angular/router';
import { BehaviorSubject, of, throwError } from 'rxjs';
import { describe, it, expect, beforeEach, vi } from 'vitest';

describe('CustomCurrentUserComponent', () => {
  let component: CustomCurrentUserComponent;
  let fixture: ComponentFixture<CustomCurrentUserComponent>;
  let currentUserSubject: BehaviorSubject<any>;
  let fotoPerfilSubject: BehaviorSubject<string | null>;
  let authServiceMock: any;
  let perfilServiceMock: any;
  let perfilStateMock: any;

  beforeEach(async () => {
    currentUserSubject = new BehaviorSubject({ isAuthenticated: false, userName: '' });
    fotoPerfilSubject = new BehaviorSubject<string | null>(null);

    authServiceMock = {
      navigateToLogin: vi.fn(),
      logout: vi.fn().mockReturnValue(of(true)),
    };

    perfilServiceMock = {
      get: vi.fn().mockReturnValue(of({ fotoPerfil: 'data:image/png;base64,test' })),
    };

    perfilStateMock = {
      fotoPerfil$: fotoPerfilSubject.asObservable(),
      setFotoPerfil: vi.fn((foto) => fotoPerfilSubject.next(foto)),
    };

    const configStateMock = {
      getOne$: (key: string) => {
        if (key === 'currentUser') {
          return currentUserSubject.asObservable();
        }
        return of(null);
      },
      getDeep$: () => of(null),
      getOne: (key: string) => (key === 'currentUser' ? currentUserSubject.getValue() : null),
      getAll: () => ({}),
    };

    await TestBed.configureTestingModule({
      imports: [CustomCurrentUserComponent],
      providers: [
        provideRouter([]),
        { provide: ConfigStateService, useValue: configStateMock },
        { provide: AuthService, useValue: authServiceMock },
        { provide: PerfilService, useValue: perfilServiceMock },
        { provide: PerfilStateService, useValue: perfilStateMock },
      ],
    }).compileComponents();

    fixture = TestBed.createComponent(CustomCurrentUserComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('debería crearse', () => {
    expect(component).toBeTruthy();
  });

  it('debería mostrar el botón de iniciar sesión cuando el usuario no está autenticado', () => {
    const compiled = fixture.nativeElement as HTMLElement;
    const loginBtn = compiled.querySelector('button');
    expect(loginBtn?.textContent).toContain('Login');
  });

  it('debería invocar a navigateToLogin al hacer clic en iniciar sesión', () => {
    const compiled = fixture.nativeElement as HTMLElement;
    const loginBtn = compiled.querySelector('button') as HTMLButtonElement;
    loginBtn.click();
    expect(authServiceMock.navigateToLogin).toHaveBeenCalled();
  });

  it('debería cargar el perfil reactivamente cuando el usuario se autentica', async () => {
    currentUserSubject.next({ isAuthenticated: true, userName: 'TestUser' });
    fixture.detectChanges();
    await fixture.whenStable();

    expect(perfilServiceMock.get).toHaveBeenCalled();
    expect(perfilStateMock.setFotoPerfil).toHaveBeenCalledWith('data:image/png;base64,test');

    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.textContent).toContain('TestUser');
  });

  it('debería limpiar la foto de perfil al pasar de autenticado a invitado', async () => {
    currentUserSubject.next({ isAuthenticated: true, id: 'u1', userName: 'TestUser' });
    fixture.detectChanges();
    await fixture.whenStable();

    perfilStateMock.setFotoPerfil.mockClear();

    currentUserSubject.next({ isAuthenticated: false, userName: '' });
    fixture.detectChanges();
    await fixture.whenStable();

    expect(perfilStateMock.setFotoPerfil).toHaveBeenCalledWith(null);
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('button')?.textContent).toContain('Login');
  });

  it('debería dejar fotoPerfil en null si falla perfilService.get()', async () => {
    perfilServiceMock.get.mockReturnValueOnce(throwError(() => new Error('Error de red')));
    perfilStateMock.setFotoPerfil.mockClear();

    currentUserSubject.next({ isAuthenticated: true, id: 'u1', userName: 'TestUser' });
    fixture.detectChanges();
    await fixture.whenStable();

    expect(perfilStateMock.setFotoPerfil).toHaveBeenCalledWith(null);
  });

  it('debería limpiar la foto de perfil y cerrar sesión en logout', () => {
    perfilStateMock.setFotoPerfil.mockClear();
    component.logout();
    expect(perfilStateMock.setFotoPerfil).toHaveBeenCalledWith(null);
    expect(authServiceMock.logout).toHaveBeenCalled();
  });
});
