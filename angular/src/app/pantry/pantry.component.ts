import { Component, OnInit, ViewChild, ChangeDetectorRef, DestroyRef, inject } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { CommonModule } from '@angular/common';
import {
  ReactiveFormsModule,
  FormBuilder,
  FormGroup,
  Validators,
  AbstractControl,
  ValidationErrors,
} from '@angular/forms';
import { ListService, LocalizationModule, LocalizationService } from '@abp/ng.core';
import {
  ConfirmationService,
  Confirmation,
  ToasterService,
  ThemeSharedModule,
} from '@abp/ng.theme.shared';
import { DespensaService } from '../proxy/despensa/despensa.service';
import { DespensaDto, GetDespensaListInput } from '../proxy/despensa/models';
import { EstadoVencimiento } from '../proxy/despensa/estado-vencimiento.enum';
import { AlertsComponent } from '../alertas/alerts.component';
import { RouterModule } from '@angular/router';

export function noSoloEspaciosValidator(control: AbstractControl): ValidationErrors | null {
  const value = control.value;
  if (typeof value === 'string' && value.trim().length === 0) {
    return { soloEspacios: true };
  }
  return null;
}

export function fechaValidaValidator(control: AbstractControl): ValidationErrors | null {
  const value = control.value;
  if (!value) return null;

  if (typeof value === 'string') {
    const regex = /^\d{4}-\d{2}-\d{2}$/;
    if (!regex.test(value)) {
      return { fechaInvalida: true };
    }

    const [anioStr, mesStr, diaStr] = value.split('-');
    const anio = parseInt(anioStr, 10);
    const mes = parseInt(mesStr, 10);
    const dia = parseInt(diaStr, 10);
    const fecha = new Date(anio, mes - 1, dia);

    if (fecha.getFullYear() !== anio || fecha.getMonth() !== mes - 1 || fecha.getDate() !== dia) {
      return { fechaInvalida: true };
    }
  } else if (value instanceof Date && isNaN(value.getTime())) {
    return { fechaInvalida: true };
  }

  return null;
}

@Component({
  selector: 'app-pantry',
  standalone: true,
  imports: [
    CommonModule,
    ReactiveFormsModule,
    RouterModule,
    LocalizationModule,
    ThemeSharedModule,
    AlertsComponent,
  ],
  providers: [ListService],
  templateUrl: './pantry.component.html',
  styles: [
    `
      .expiration-date-text {
        display: inline-block;
        min-width: 72px;
        font-variant-numeric: tabular-nums;
      }

      .expiration-badge {
        display: inline-flex;
        align-items: center;
        justify-content: center;
        min-width: 124px;
        padding: 0.35rem 0.65rem;
        font-weight: 600;
        text-align: center;
      }

      @media (min-width: 886px) and (max-width: 1024px) {
        .pantry-table th,
        .pantry-table td {
          padding: 0.45rem 0.35rem;
          font-size: 0.9rem;
        }

        .pantry-table .btn-sm {
          padding: 0.2rem 0.45rem;
          font-size: 0.8rem;
        }

        .expiration-date-text {
          min-width: 62px;
        }

        .expiration-badge {
          min-width: 104px;
          padding: 0.28rem 0.45rem;
        }
      }

      @media (max-width: 885.98px) {
        .pantry-table thead {
          display: none;
        }

        .pantry-table,
        .pantry-table tbody,
        .pantry-table tr {
          display: block;
          width: 100%;
        }

        .pantry-table tr {
          border: 1px solid var(--bs-border-color, #dee2e6);
          border-radius: 0.5rem;
          padding: 0.75rem;
          margin-bottom: 0.75rem;
          background-color: var(--bs-card-bg, #ffffff);
          color: var(--bs-card-color, #212529);
        }

        .pantry-table td {
          display: flex;
          flex-wrap: wrap;
          justify-content: space-between;
          align-items: center;
          gap: 0.5rem;
          padding: 0.35rem 0;
          border: 0;
          background-color: transparent !important;
          box-shadow: none !important;
          white-space: normal !important;
          text-align: right;
        }

        .pantry-expiration-group,
        .pantry-actions-group {
          flex-wrap: wrap;
          justify-content: flex-end;
        }

        .pantry-table td::before {
          content: attr(data-label);
          font-weight: 600;
          font-size: 0.85rem;
          color: var(--bs-secondary-color, #6c757d);
          text-align: left;
          flex-shrink: 0;
        }

        .pantry-table td:first-child {
          font-size: 1rem;
          padding-top: 0;
          padding-bottom: 0.5rem;
          margin-bottom: 0.25rem;
          border-bottom: 1px solid var(--bs-border-color-translucent, rgba(0, 0, 0, 0.08));
          text-align: left;
        }

        .pantry-table td:first-child::before {
          display: none;
        }

        .pantry-table td:last-child {
          justify-content: flex-end;
          flex-wrap: wrap;
          padding-top: 0.5rem;
          padding-bottom: 0;
          margin-top: 0.25rem;
          border-top: 1px solid var(--bs-border-color-translucent, rgba(0, 0, 0, 0.08));
        }

        .pantry-table td:last-child::before {
          display: none;
        }
      }
    `,
  ],
})
export class PantryComponent implements OnInit {
  readonly EstadoVencimiento = EstadoVencimiento;

  private debeRecargarAlertas = true;
  private pendienteCargarAlertas = false;
  private itemsPendientesAlerta?: DespensaDto[];
  private _alertsComponent?: AlertsComponent;

  @ViewChild(AlertsComponent)
  set alertsComponent(comp: AlertsComponent | undefined) {
    this._alertsComponent = comp;
    if (comp && this.pendienteCargarAlertas) {
      this.pendienteCargarAlertas = false;
      const items = this.itemsPendientesAlerta;
      this.itemsPendientesAlerta = undefined;
      queueMicrotask(() => {
        if (items !== undefined) {
          comp.loadAlertas(items);
        } else {
          comp.loadAlertas();
        }
      });
    }
  }
  get alertsComponent(): AlertsComponent | undefined {
    return this._alertsComponent;
  }

  items: DespensaDto[] = [];
  totalCount = 0;
  soloConsumidos = false;

  // Estados de la UI
  isLoading = false;
  hasError = false;

  // Modal de Edición de Fecha
  isModalOpen = false;
  isSaving = false;
  editingId: string | null = null;
  editItemNombre: string | null = null;
  form!: FormGroup;
  fechaInputInvalid = false;

  // Modal de Nota Privada
  isNotaModalOpen = false;
  isSavingNota = false;
  isLoadingNota = false;
  tieneNotaExistente = false;
  notaItemId: string | null = null;
  notaItemNombre: string | null = null;
  notaForm!: FormGroup;

  private readonly destroyRef = inject(DestroyRef);

  constructor(
    public readonly list: ListService,
    private despensaService: DespensaService,
    private confirmation: ConfirmationService,
    private toaster: ToasterService,
    private localizationService: LocalizationService,
    private fb: FormBuilder,
    private cdr: ChangeDetectorRef,
  ) {
    this.buildForms();
  }

  ngOnInit(): void {
    this.hookList();
  }

  buildForms() {
    this.form = this.fb.group({
      fechaVencimiento: [null, [fechaValidaValidator]],
    });

    this.notaForm = this.fb.group({
      contenido: ['', [Validators.required, noSoloEspaciosValidator, Validators.maxLength(500)]],
    });
  }

  getNombreProducto(item: {
    nombreProductoEs?: string | null;
    nombreProductoEn?: string | null;
  }): string | null {
    const lang = (this.localizationService.currentLang || '').toLowerCase();
    if (lang.startsWith('en')) {
      return item.nombreProductoEn || item.nombreProductoEs || null;
    }
    return item.nombreProductoEs || item.nombreProductoEn || null;
  }

  onFechaInput(event: Event) {
    const input = event.target as HTMLInputElement;
    this.fechaInputInvalid = input.validity.badInput;
  }

  setSoloConsumidos(value: boolean) {
    if (this.soloConsumidos === value) return;
    this.soloConsumidos = value;
    this.items = [];
    this.totalCount = 0;
    this.isLoading = true;
    this.hasError = false;
    this.list.page = 0;
    this.list.get();
  }

  private dispararCargaAlertas(itemsPrecargados?: DespensaDto[]): void {
    if (!this._alertsComponent) {
      this.pendienteCargarAlertas = true;
      this.itemsPendientesAlerta = itemsPrecargados;
      return;
    }
    this.pendienteCargarAlertas = false;
    this.itemsPendientesAlerta = undefined;
    if (itemsPrecargados !== undefined) {
      this._alertsComponent.loadAlertas(itemsPrecargados);
    } else {
      this._alertsComponent.loadAlertas();
    }
  }

  hookList() {
    this.isLoading = true;
    this.hasError = false;

    this.list.isLoading$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(loading => {
      this.isLoading = loading;
      this.cdr.detectChanges();
    });

    this.list.requestStatus$.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(status => {
      if (status === 'error') {
        this.hasError = true;
        this.isLoading = false;
        this.cdr.detectChanges();
      } else if (status === 'success') {
        this.hasError = false;
        this.cdr.detectChanges();
      }
    });

    const streamCreator = (query: GetDespensaListInput) =>
      this.despensaService.getList(
        { ...query, soloConsumidos: this.soloConsumidos },
        { skipHandleError: true },
      );

    this.list
      .hookToQuery(streamCreator)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: response => {
          this.items = response.items ?? [];
          this.totalCount = response?.totalCount ?? 0;

          if (this.items.length === 0 && this.totalCount > 0 && this.list.page > 0) {
            this.list.page = this.list.page - 1;
            return;
          }

          if (this.debeRecargarAlertas) {
            this.debeRecargarAlertas = false;
            if (
              !this.soloConsumidos &&
              this.list.page === 0 &&
              this.totalCount <= this.items.length
            ) {
              this.dispararCargaAlertas(this.items);
            } else {
              this.dispararCargaAlertas();
            }
          }

          this.isLoading = false;
          this.cdr.detectChanges();
        },
        error: () => {
          this.hasError = true;
          this.isLoading = false;
          this.cdr.detectChanges();
        },
      });
  }

  loadItems() {
    this.debeRecargarAlertas = true;
    this.hasError = false;
    this.list.get();
  }

  // Modal Fecha de Vencimiento
  openEditModal(item: DespensaDto) {
    this.editingId = item.id ?? null;
    this.editItemNombre = this.getNombreProducto(item);
    this.fechaInputInvalid = false;

    let fechaFormateada: string | null = null;
    if (item.fechaVencimiento) {
      const fechaStr =
        typeof item.fechaVencimiento === 'string'
          ? item.fechaVencimiento
          : new Date(item.fechaVencimiento).toISOString();
      fechaFormateada = fechaStr.split('T')[0];
    }

    this.form.patchValue({
      fechaVencimiento: fechaFormateada,
    });
    this.isModalOpen = true;
  }

  closeModal() {
    this.isModalOpen = false;
    this.editingId = null;
    this.editItemNombre = null;
    this.isSaving = false;
    this.fechaInputInvalid = false;
    this.form.reset();
  }

  save() {
    if (this.form.invalid || !this.editingId || this.fechaInputInvalid) return;
    this.isSaving = true;
    const formValue = {
      fechaVencimiento: this.form.value.fechaVencimiento || null,
    };

    this.despensaService.update(this.editingId, formValue, { skipHandleError: true }).subscribe({
      next: () => {
        this.debeRecargarAlertas = true;
        this.isSaving = false;
        this.closeModal();
        this.list.get();
      },
      error: () => {
        this.isSaving = false;
        this.toaster.error('::Pantry:Error:SaveFailed', '::Pantry:Error:ConnectionTitle');
        this.cdr.detectChanges();
      },
    });
  }

  // Modal Nota Privada
  openNotaModal(item: DespensaDto) {
    if (!item.id) return;
    const itemIdSolicitado = item.id;
    this.notaItemId = itemIdSolicitado;
    this.notaItemNombre = this.getNombreProducto(item);
    this.tieneNotaExistente = false;
    this.isLoadingNota = true;
    this.isNotaModalOpen = true;
    this.notaForm.reset({ contenido: '' });

    this.despensaService.getNotaPrivada(itemIdSolicitado, { skipHandleError: true }).subscribe({
      next: nota => {
        if (this.notaItemId !== itemIdSolicitado) return;
        const contenido = nota?.contenido ?? '';
        this.tieneNotaExistente = contenido.trim().length > 0;
        this.notaForm.patchValue({ contenido });
        this.isLoadingNota = false;
        this.cdr.detectChanges();
      },
      error: () => {
        if (this.notaItemId !== itemIdSolicitado) return;
        this.closeNotaModal();
        this.toaster.error('::Pantry:Error:LoadFailed', '::Pantry:Error:ConnectionTitle');
        this.cdr.detectChanges();
      },
    });
  }

  closeNotaModal() {
    this.isNotaModalOpen = false;
    this.notaItemId = null;
    this.notaItemNombre = null;
    this.tieneNotaExistente = false;
    this.isSavingNota = false;
    this.isLoadingNota = false;
    this.notaForm.reset({ contenido: '' });
  }

  saveNota() {
    if (this.notaForm.invalid || !this.notaItemId) return;
    const contenido = (this.notaForm.value.contenido || '').trim();
    if (!contenido) return;

    this.isSavingNota = true;
    this.despensaService
      .guardarNotaPrivada(this.notaItemId, { contenido }, { skipHandleError: true })
      .subscribe({
        next: () => {
          this.isSavingNota = false;
          this.closeNotaModal();
        },
        error: () => {
          this.isSavingNota = false;
          this.toaster.error('::Pantry:Error:SaveFailed', '::Pantry:Error:ConnectionTitle');
          this.cdr.detectChanges();
        },
      });
  }

  deleteNota() {
    if (!this.notaItemId || !this.tieneNotaExistente) return;
    const itemId = this.notaItemId;

    this.confirmation
      .warn('', '::Pantry:DeleteConfirmation')
      .subscribe((status: Confirmation.Status) => {
        if (status === Confirmation.Status.confirm && this.notaItemId === itemId) {
          this.isSavingNota = true;
          this.despensaService.eliminarNotaPrivada(itemId, { skipHandleError: true }).subscribe({
            next: () => {
              this.isSavingNota = false;
              this.closeNotaModal();
            },
            error: () => {
              this.isSavingNota = false;
              this.toaster.error('::Pantry:Error:DeleteFailed', '::Pantry:Error:ConnectionTitle');
              this.cdr.detectChanges();
            },
          });
        }
      });
  }

  // Consumir / Eliminar
  marcarConsumido(id: string) {
    this.confirmation
      .warn('', '::Pantry:ConsumeConfirmation')
      .subscribe((status: Confirmation.Status) => {
        if (status === Confirmation.Status.confirm) {
          this.despensaService.marcarConsumido(id, { skipHandleError: true }).subscribe({
            next: () => {
              this.debeRecargarAlertas = true;
              this.alertsComponent?.eliminarNombreItem(id);
              this.list.get();
            },
            error: () => {
              this.toaster.error('::Pantry:Error:ConsumeFailed', '::Pantry:Error:ConnectionTitle');
            },
          });
        }
      });
  }

  deleteItem(id: string) {
    this.confirmation
      .warn('', '::Pantry:DeleteConfirmation')
      .subscribe((status: Confirmation.Status) => {
        if (status === Confirmation.Status.confirm) {
          this.despensaService.delete(id, { skipHandleError: true }).subscribe({
            next: () => {
              this.debeRecargarAlertas = true;
              this.alertsComponent?.eliminarNombreItem(id);
              this.list.get();
            },
            error: () => {
              this.toaster.error('::Pantry:Error:DeleteFailed', '::Pantry:Error:ConnectionTitle');
            },
          });
        }
      });
  }
}
