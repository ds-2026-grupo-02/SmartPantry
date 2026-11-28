import { ChangeDetectorRef, Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { LocalizationModule } from '@abp/ng.core';
import { ToasterService } from '@abp/ng.theme.shared';
import { PreferenciaService } from '../proxy/preferencias/preferencia.service';
import { PreferenciaDto, UpdatePreferenciaDto } from '../proxy/preferencias/models';

// Replican PreferenciaUsuarioConsts del backend (SmartPantry.Domain.Shared).
const MAX_NOMBRE_LENGTH = 64;
const MAX_ITEMS_POR_LISTA = 50;

@Component({
  selector: 'app-preferences',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, LocalizationModule],
  templateUrl: './preferences.component.html',
  styleUrls: ['./preferences.component.scss'],
})
export class PreferencesComponent implements OnInit {
  private fb = inject(FormBuilder);
  private preferenciaService = inject(PreferenciaService);
  private toaster = inject(ToasterService);
  private cdr = inject(ChangeDetectorRef);

  form!: FormGroup;

  alergenos: string[] = [];
  ingredientes: string[] = [];

  isLoading = false;
  isSaving = false;
  hasError = false;
  saveSuccess = false;
  errorMessage: string | null = null;

  alergenoError: string | null = null;
  ingredienteError: string | null = null;

  ngOnInit(): void {
    this.buildForm();
    this.cargar();
  }

  buildForm(): void {
    this.form = this.fb.group({
      mostrarAlertas: [true],
      nuevoAlergeno: [''],
      nuevoIngrediente: [''],
    });
  }

  cargar(): void {
    this.isLoading = true;
    this.hasError = false;
    this.errorMessage = null;

    this.preferenciaService.get({ skipHandleError: true }).subscribe({
      next: (dto: PreferenciaDto) => {
        this.isLoading = false;
        this.alergenos = [...(dto?.alergenos || [])];
        this.ingredientes = [...(dto?.ingredientes || [])];
        this.form.patchValue({
          mostrarAlertas: dto?.mostrarAlertas ?? true,
        });
        this.cdr.markForCheck();
      },
      error: () => {
        this.isLoading = false;
        this.hasError = true;
        this.cdr.markForCheck();
      },
    });
  }

  alCambiarAlertas(): void {
    this.saveSuccess = false;
  }

  agregarAlergeno(): void {
    this.alergenoError = null;
    const rawValue = this.form.get('nuevoAlergeno')?.value ?? '';
    const term = typeof rawValue === 'string' ? rawValue.trim() : '';

    if (!term) {
      this.alergenoError = '::Preferences:Validation:Empty';
      return;
    }

    if (term.length > MAX_NOMBRE_LENGTH) {
      this.alergenoError = '::Preferences:Validation:MaxLength';
      return;
    }

    const yaExiste = this.alergenos.some(a => a.trim().toLowerCase() === term.toLowerCase());
    if (yaExiste) {
      this.alergenoError = '::Preferences:Validation:Duplicate';
      return;
    }

    if (this.alergenos.length >= MAX_ITEMS_POR_LISTA) {
      this.alergenoError = '::Preferences:Validation:MaxItems';
      return;
    }

    this.alergenos.push(term);
    this.form.get('nuevoAlergeno')?.reset('');
    this.saveSuccess = false;
  }

  quitarAlergeno(index: number): void {
    if (index >= 0 && index < this.alergenos.length) {
      this.alergenos.splice(index, 1);
      this.alergenoError = null;
      this.saveSuccess = false;
    }
  }

  agregarIngrediente(): void {
    this.ingredienteError = null;
    const rawValue = this.form.get('nuevoIngrediente')?.value ?? '';
    const term = typeof rawValue === 'string' ? rawValue.trim() : '';

    if (!term) {
      this.ingredienteError = '::Preferences:Validation:Empty';
      return;
    }

    if (term.length > MAX_NOMBRE_LENGTH) {
      this.ingredienteError = '::Preferences:Validation:MaxLength';
      return;
    }

    const yaExiste = this.ingredientes.some(i => i.trim().toLowerCase() === term.toLowerCase());
    if (yaExiste) {
      this.ingredienteError = '::Preferences:Validation:Duplicate';
      return;
    }

    if (this.ingredientes.length >= MAX_ITEMS_POR_LISTA) {
      this.ingredienteError = '::Preferences:Validation:MaxItems';
      return;
    }

    this.ingredientes.push(term);
    this.form.get('nuevoIngrediente')?.reset('');
    this.saveSuccess = false;
  }

  quitarIngrediente(index: number): void {
    if (index >= 0 && index < this.ingredientes.length) {
      this.ingredientes.splice(index, 1);
      this.ingredienteError = null;
      this.saveSuccess = false;
    }
  }

  guardar(): void {
    if (this.isSaving) {
      return;
    }

    // Si quedó texto escrito sin apretar "Agregar", se agrega ahora (o se avisa si no es válido).
    this.alergenoError = null;
    this.ingredienteError = null;
    this.agregarTerminosPendientes();
    if (this.alergenoError || this.ingredienteError) {
      return;
    }

    this.isSaving = true;
    this.saveSuccess = false;
    this.errorMessage = null;

    const input: UpdatePreferenciaDto = {
      alergenos: [...this.alergenos],
      ingredientes: [...this.ingredientes],
      mostrarAlertas: !!this.form.get('mostrarAlertas')?.value,
    };

    this.preferenciaService.update(input, { skipHandleError: true }).subscribe({
      next: (dto: PreferenciaDto) => {
        this.isSaving = false;
        this.saveSuccess = true;
        this.alergenos = [...(dto?.alergenos || [])];
        this.ingredientes = [...(dto?.ingredientes || [])];
        this.form.patchValue({
          mostrarAlertas: dto?.mostrarAlertas ?? input.mostrarAlertas,
        });
        this.toaster.success('::Preferences:SavedSuccess');
        this.cdr.markForCheck();
      },
      error: (err: any) => {
        this.isSaving = false;
        const serverMessage = err?.error?.error?.message;
        const mensaje = serverMessage || '::Preferences:SaveError';

        this.errorMessage = mensaje;
        this.toaster.error(mensaje);
        this.cdr.markForCheck();
      },
    });
  }

  private agregarTerminosPendientes(): void {
    if (this.textoPendiente('nuevoAlergeno')) {
      this.agregarAlergeno();
    }
    if (this.textoPendiente('nuevoIngrediente')) {
      this.agregarIngrediente();
    }
  }

  private textoPendiente(control: string): boolean {
    const valor = this.form.get(control)?.value;
    return typeof valor === 'string' && valor.trim().length > 0;
  }
}
