import { ChangeDetectorRef, Component, DestroyRef, OnInit, inject } from '@angular/core';
import { Location } from '@angular/common';
import { ActivatedRoute, Router } from '@angular/router';
import { FormArray, FormBuilder, FormControl, FormGroup, Validators } from '@angular/forms';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { Subscription } from 'rxjs';
import { LocalizationService } from '@abp/ng.core';
import { ToasterService } from '@abp/ng.theme.shared';
import { ProductoService } from '../../proxy/productos/producto.service';
import type { ExternalProductDto, ProductoDto } from '../../proxy/productos/models';
import { DespensaService } from '../../proxy/despensa/despensa.service';
import { DetalleProductoPanelComponent } from './detalle-producto-panel.component';
import { ModalActualizarProductoComponent } from './modal-actualizar-producto.component';
import {
  ClaveCampoProducto,
  DiferenciaCampoProducto,
  compararProductoConExterno,
  construirDtoActualizacionProducto,
} from './comparador-producto';
import {
  CANTIDAD_UNIDADES_MAX,
  CANTIDAD_UNIDADES_MIN,
  DetalleProductoViewModel,
  EstadoProductoGuardado,
  ProgresoLoteDespensa,
  mapearDesdeProductoExterno,
  mapearDesdeProductoGuardado,
} from './detalle-producto.models';
import {
  enteroEnRangoValidator,
  fechaCalendarioValidaValidator,
} from './detalle-producto.validators';

@Component({
  selector: 'app-detalle-producto',
  standalone: true,
  imports: [DetalleProductoPanelComponent, ModalActualizarProductoComponent],
  templateUrl: './detalle-producto.component.html',
})
export class DetalleProductoComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly location = inject(Location);
  private readonly fb = inject(FormBuilder);
  private readonly productoService = inject(ProductoService);
  private readonly despensaService = inject(DespensaService);
  private readonly toaster = inject(ToasterService);
  private readonly localizationService = inject(LocalizationService);
  private readonly cdr = inject(ChangeDetectorRef);
  private readonly destroyRef = inject(DestroyRef);

  producto: DetalleProductoViewModel | null = null;
  cargando = false;
  errorMensaje: string | null = null;
  guardandoProducto = false;
  agregandoDespensa = false;
  progresoLote: ProgresoLoteDespensa | null = null;

  estadoGuardado: EstadoProductoGuardado = 'no-verificado';
  productoExternoActual: ExternalProductDto | null = null;
  productoGuardadoActual: ProductoDto | null = null;
  diferenciasModal: DiferenciaCampoProducto[] = [];
  modalActualizacionAbierto = false;
  buscandoActualizaciones = false;
  actualizandoProducto = false;

  formularioDespensa!: FormGroup;
  fechaComunBadInput = false;
  fechasIndividualesBadInput: boolean[] = [];

  private codigoBarrasRuta: string | null = null;
  private productoIdRuta: string | null = null;
  private cargaSub?: Subscription;
  private verificacionGuardadoSub?: Subscription;
  private busquedaActualizacionSub?: Subscription;

  constructor() {
    this.construirFormularioDespensa();
  }

  ngOnInit(): void {
    this.route.paramMap.pipe(takeUntilDestroyed(this.destroyRef)).subscribe(params => {
      const codigoBarras = params.get('codigoBarras');
      const id = params.get('id');

      this.codigoBarrasRuta = codigoBarras ? codigoBarras.trim() : null;
      this.productoIdRuta = id ? id.trim() : null;

      this.cargarProducto(true);
    });
  }

  get fechasIndividualesArray(): FormArray<FormControl<string | null>> {
    return this.formularioDespensa.get('fechasIndividuales') as FormArray<
      FormControl<string | null>
    >;
  }

  reintentarCarga(): void {
    this.cargarProducto(false);
  }

  volver(): void {
    if (window.history.length > 1) {
      this.location.back();
    } else {
      this.router.navigate(['/pantry']);
    }
  }

  onFechaComunInput(evento: Event): void {
    const input = evento.target as HTMLInputElement;
    this.fechaComunBadInput = Boolean(input?.validity?.badInput);
  }

  onFechaIndividualInput(payload: { indice: number; evento: Event }): void {
    const input = payload.evento.target as HTMLInputElement;
    this.fechasIndividualesBadInput[payload.indice] = Boolean(input?.validity?.badInput);
  }

  onGuardarProducto(): void {
    if (!this.producto || this.producto.productoId || !this.producto.codigoBarras) {
      return;
    }
    if (
      this.guardandoProducto ||
      this.agregandoDespensa ||
      this.actualizandoProducto ||
      this.estadoGuardado === 'al-dia' ||
      this.estadoGuardado === 'desactualizado' ||
      this.estadoGuardado === 'verificando'
    ) {
      return;
    }

    this.verificacionGuardadoSub?.unsubscribe();
    this.guardandoProducto = true;
    this.productoService
      .saveFromExternal(
        { codigoBarras: this.producto.codigoBarras },
        { skipHandleError: true }
      )
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (productoGuardado: ProductoDto) => {
          this.productoGuardadoActual = productoGuardado;
          this.productoExternoActual = null;
          this.estadoGuardado = 'no-verificado';
          this.diferenciasModal = [];
          this.producto = mapearDesdeProductoGuardado(productoGuardado);
          this.guardandoProducto = false;
          this.toaster.success('::ProductDetail:SaveSuccessMessage');
          this.cdr.detectChanges();
        },
        error: err => {
          this.guardandoProducto = false;
          const mensaje =
            this.extraerMensajeError(err) || '::ProductDetail:SaveErrorMessage';
          this.toaster.error(mensaje, '::Pantry:Error:ConnectionTitle');
          this.cdr.detectChanges();
        },
      });
  }

  onRevisarActualizacion(): void {
    if (
      this.estadoGuardado !== 'desactualizado' ||
      !this.productoGuardadoActual?.id ||
      !this.productoExternoActual ||
      this.diferenciasModal.length === 0 ||
      this.actualizandoProducto
    ) {
      return;
    }

    this.modalActualizacionAbierto = true;
    this.cdr.detectChanges();
  }

  onBuscarActualizaciones(): void {
    if (
      !this.producto ||
      this.producto.origen !== 'interno' ||
      !this.producto.codigoBarras ||
      !this.productoGuardadoActual?.id ||
      this.buscandoActualizaciones ||
      this.actualizandoProducto ||
      this.agregandoDespensa
    ) {
      return;
    }

    const productoLocal = this.productoGuardadoActual;
    this.buscandoActualizaciones = true;
    this.busquedaActualizacionSub?.unsubscribe();

    this.busquedaActualizacionSub = this.productoService
      .searchByBarcode({ codigoBarras: this.producto.codigoBarras }, { skipHandleError: true })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (externo: ExternalProductDto) => {
          this.buscandoActualizaciones = false;
          if (!externo) {
            this.toaster.error(
              '::ProductDetail:NotFoundMessage',
              '::Pantry:Error:ConnectionTitle'
            );
            this.cdr.detectChanges();
            return;
          }

          const diferencias = compararProductoConExterno(productoLocal, externo);
          if (diferencias.length === 0) {
            this.toaster.info('::ProductDetail:AlreadyUpToDateMessage');
          } else {
            this.productoExternoActual = externo;
            this.diferenciasModal = diferencias;
            this.modalActualizacionAbierto = true;
          }
          this.cdr.detectChanges();
        },
        error: err => {
          this.buscandoActualizaciones = false;
          const mensaje =
            this.extraerMensajeError(err) || '::ProductDetail:CheckUpdatesErrorMessage';
          this.toaster.error(mensaje, '::Pantry:Error:ConnectionTitle');
          this.cdr.detectChanges();
        },
      });
  }

  onCancelarActualizacion(): void {
    if (this.actualizandoProducto) {
      return;
    }
    this.modalActualizacionAbierto = false;
    this.cdr.detectChanges();
  }

  onConfirmarActualizacion(camposSeleccionados: ClaveCampoProducto[]): void {
    if (
      !this.productoGuardadoActual?.id ||
      !this.productoExternoActual ||
      this.actualizandoProducto ||
      camposSeleccionados.length === 0
    ) {
      return;
    }

    const productoId = this.productoGuardadoActual.id;
    const dto = construirDtoActualizacionProducto(
      this.productoGuardadoActual,
      this.productoExternoActual,
      new Set(camposSeleccionados)
    );

    this.actualizandoProducto = true;
    this.productoService
      .update(productoId, dto, { skipHandleError: true })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (actualizado: ProductoDto) => {
          this.actualizandoProducto = false;
          this.modalActualizacionAbierto = false;
          this.diferenciasModal = [];
          this.toaster.success('::ProductDetail:UpdateSuccessMessage');

          if (this.codigoBarrasRuta) {
            const idDestino = actualizado.id ?? productoId;
            this.router.navigate(['/products', idDestino]);
          } else {
            this.productoGuardadoActual = actualizado;
            this.productoExternoActual = null;
            this.producto = mapearDesdeProductoGuardado(actualizado);
          }

          this.cdr.detectChanges();
        },
        error: err => {
          this.actualizandoProducto = false;
          const mensaje =
            this.extraerMensajeError(err) || '::ProductDetail:UpdateErrorMessage';
          this.toaster.error(mensaje, '::Pantry:Error:ConnectionTitle');
          this.cdr.detectChanges();
        },
      });
  }

  onAgregarADespensa(): void {
    if (
      !this.producto ||
      this.guardandoProducto ||
      this.buscandoActualizaciones ||
      this.actualizandoProducto ||
      this.agregandoDespensa
    ) {
      return;
    }

    const tieneBadInput = this.formularioDespensa.get('usarFechasIndividuales')?.value
      ? this.fechasIndividualesBadInput.some(Boolean)
      : this.fechaComunBadInput;

    if (this.formularioDespensa.invalid || tieneBadInput) {
      this.formularioDespensa.markAllAsTouched();
      return;
    }

    const fechasAEnviar = this.construirFechasAEnviar();
    if (fechasAEnviar.length === 0) {
      return;
    }

    this.agregandoDespensa = true;
    this.progresoLote = { completados: 0, total: fechasAEnviar.length };

    const productoIdExistente = this.producto.productoId ?? this.productoGuardadoActual?.id ?? null;
    if (productoIdExistente) {
      this.crearItemsSecuencialmente(productoIdExistente, fechasAEnviar, 0);
      return;
    }

    if (!this.producto.codigoBarras) {
      this.agregandoDespensa = false;
      this.progresoLote = null;
      return;
    }

    // Si aún proviene del proveedor externo, primero se guarda (idempotente por código de barras)
    this.verificacionGuardadoSub?.unsubscribe();
    this.productoService
      .saveFromExternal(
        { codigoBarras: this.producto.codigoBarras },
        { skipHandleError: true }
      )
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (productoGuardado: ProductoDto) => {
          this.productoGuardadoActual = productoGuardado;
          this.productoExternoActual = null;
          this.estadoGuardado = 'no-verificado';
          this.diferenciasModal = [];
          this.producto = mapearDesdeProductoGuardado(productoGuardado);
          if (!productoGuardado.id) {
            this.finalizarErrorTotalDespensa();
            return;
          }
          this.crearItemsSecuencialmente(productoGuardado.id, fechasAEnviar, 0);
        },
        error: err => {
          this.finalizarErrorTotalDespensa(err);
        },
      });
  }

  private construirFormularioDespensa(): void {
    this.formularioDespensa = this.fb.group({
      cantidadUnidades: [
        1,
        [
          Validators.required,
          enteroEnRangoValidator(CANTIDAD_UNIDADES_MIN, CANTIDAD_UNIDADES_MAX),
        ],
      ],
      usarFechasIndividuales: [false],
      fechaVencimientoComun: [null, [fechaCalendarioValidaValidator]],
      fechasIndividuales: this.fb.array<FormControl<string | null>>([]),
    });

    this.formularioDespensa
      .get('cantidadUnidades')
      ?.valueChanges.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.sincronizarFechasIndividuales());

    this.formularioDespensa
      .get('usarFechasIndividuales')
      ?.valueChanges.pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(() => this.sincronizarFechasIndividuales());
  }

  private sincronizarFechasIndividuales(): void {
    const cantidadRaw = Number(this.formularioDespensa.get('cantidadUnidades')?.value);
    const cantidadValida =
      Number.isInteger(cantidadRaw) &&
      cantidadRaw >= CANTIDAD_UNIDADES_MIN &&
      cantidadRaw <= CANTIDAD_UNIDADES_MAX
        ? cantidadRaw
        : 0;

    const usarIndividualesCtrl = this.formularioDespensa.get('usarFechasIndividuales');
    if (cantidadValida <= 1 && usarIndividualesCtrl?.value) {
      // Si se reduce a 1 unidad, pasamos la primera fecha individual al campo común para no perderla
      const primeraFecha = this.fechasIndividualesArray.at(0)?.value ?? null;
      usarIndividualesCtrl.setValue(false, { emitEvent: false });
      if (primeraFecha && !this.formularioDespensa.get('fechaVencimientoComun')?.value) {
        this.formularioDespensa.get('fechaVencimientoComun')?.setValue(primeraFecha);
      }
      this.fechasIndividualesArray.clear();
      this.fechasIndividualesBadInput = [];
      return;
    }

    if (!usarIndividualesCtrl?.value) {
      this.fechasIndividualesArray.clear();
      this.fechasIndividualesBadInput = [];
      return;
    }

    if (cantidadValida === 0) {
      return;
    }

    const fechaComun = (this.formularioDespensa.get('fechaVencimientoComun')?.value || null) as
      | string
      | null;

    while (this.fechasIndividualesArray.length < cantidadValida) {
      this.fechasIndividualesArray.push(
        new FormControl<string | null>(fechaComun, [fechaCalendarioValidaValidator])
      );
      this.fechasIndividualesBadInput.push(false);
    }

    while (this.fechasIndividualesArray.length > cantidadValida) {
      this.fechasIndividualesArray.removeAt(this.fechasIndividualesArray.length - 1);
      this.fechasIndividualesBadInput.pop();
    }
  }

  private construirFechasAEnviar(): (string | null)[] {
    const usarIndividuales = Boolean(
      this.formularioDespensa.get('usarFechasIndividuales')?.value
    );

    if (usarIndividuales) {
      return this.fechasIndividualesArray.controls.map(ctrl => ctrl.value || null);
    }

    const cantidad = Number(this.formularioDespensa.get('cantidadUnidades')?.value);
    const fechaComun = (this.formularioDespensa.get('fechaVencimientoComun')?.value || null) as
      | string
      | null;

    return Array.from({ length: cantidad }, () => fechaComun);
  }

  private crearItemsSecuencialmente(
    productoId: string,
    fechasAEnviar: (string | null)[],
    indice: number
  ): void {
    if (indice >= fechasAEnviar.length) {
      const totalCreados = fechasAEnviar.length;
      this.agregandoDespensa = false;
      this.progresoLote = null;
      this.resetearFormularioDespensa();

      const mensaje =
        totalCreados === 1
          ? this.localizationService.instant('::ProductDetail:AddToPantrySuccessOne')
          : this.localizationService.instant(
              '::ProductDetail:AddToPantrySuccessMore',
              String(totalCreados)
            );
      this.toaster.success(mensaje);
      this.cdr.detectChanges();
      return;
    }

    const fechaVencimiento = fechasAEnviar[indice];
    this.despensaService
      .create({ productoId, fechaVencimiento }, { skipHandleError: true })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: () => {
          this.progresoLote = {
            completados: indice + 1,
            total: fechasAEnviar.length,
          };
          this.crearItemsSecuencialmente(productoId, fechasAEnviar, indice + 1);
        },
        error: err => {
          if (indice === 0) {
            this.finalizarErrorTotalDespensa(err);
          } else {
            this.finalizarErrorParcialDespensa(fechasAEnviar, indice);
          }
        },
      });
  }

  private finalizarErrorTotalDespensa(err?: unknown): void {
    this.agregandoDespensa = false;
    this.progresoLote = null;
    // Se conserva exactamente todo lo ingresado en el formulario
    const mensaje = this.extraerMensajeError(err) || '::ProductDetail:AddToPantryError';
    this.toaster.error(mensaje, '::Pantry:Error:ConnectionTitle');
    this.cdr.detectChanges();
  }

  private finalizarErrorParcialDespensa(
    fechasAEnviar: (string | null)[],
    creados: number
  ): void {
    this.agregandoDespensa = false;
    this.progresoLote = null;

    const pendientes = fechasAEnviar.slice(creados);
    const usarIndividuales = Boolean(
      this.formularioDespensa.get('usarFechasIndividuales')?.value
    );

    // Conservamos exactamente las unidades/fechas pendientes para evitar duplicar las ya creadas
    if (pendientes.length === 1) {
      this.formularioDespensa.patchValue(
        {
          cantidadUnidades: 1,
          usarFechasIndividuales: false,
          fechaVencimientoComun: pendientes[0],
        },
        { emitEvent: false }
      );
      this.fechasIndividualesArray.clear();
      this.fechasIndividualesBadInput = [];
    } else if (usarIndividuales) {
      this.formularioDespensa.patchValue(
        { cantidadUnidades: pendientes.length },
        { emitEvent: false }
      );
      this.fechasIndividualesArray.clear();
      this.fechasIndividualesBadInput = [];
      for (const fecha of pendientes) {
        this.fechasIndividualesArray.push(
          new FormControl<string | null>(fecha, [fechaCalendarioValidaValidator])
        );
        this.fechasIndividualesBadInput.push(false);
      }
    } else {
      this.formularioDespensa.patchValue(
        { cantidadUnidades: pendientes.length },
        { emitEvent: false }
      );
    }

    const mensaje =
      creados === 1
        ? this.localizationService.instant(
            '::ProductDetail:AddToPantryPartialErrorOne',
            String(pendientes.length)
          )
        : this.localizationService.instant(
            '::ProductDetail:AddToPantryPartialErrorMore',
            String(creados),
            String(pendientes.length)
          );
    this.toaster.warn(mensaje);
    this.cdr.detectChanges();
  }

  private resetearFormularioDespensa(): void {
    this.fechaComunBadInput = false;
    this.fechasIndividualesBadInput = [];
    this.fechasIndividualesArray.clear();
    this.formularioDespensa.reset(
      {
        cantidadUnidades: 1,
        usarFechasIndividuales: false,
        fechaVencimientoComun: null,
      },
      { emitEvent: false }
    );
  }

  private cargarProducto(permitirState: boolean): void {
    this.cargaSub?.unsubscribe();
    this.resetearEstadoActualizacion();
    this.errorMensaje = null;

    if (this.codigoBarrasRuta) {
      if (permitirState) {
        const stateProducto = this.leerProductoExternoDesdeState(this.codigoBarrasRuta);
        if (stateProducto) {
          this.productoExternoActual = stateProducto;
          this.producto = mapearDesdeProductoExterno(stateProducto);
          this.cargando = false;
          this.verificarProductoGuardado(this.producto.codigoBarras ?? this.codigoBarrasRuta);
          this.cdr.detectChanges();
          return;
        }
      }

      this.cargando = true;
      this.producto = null;

      this.cargaSub = this.productoService
        .searchByBarcode({ codigoBarras: this.codigoBarrasRuta }, { skipHandleError: true })
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: (externo: ExternalProductDto) => {
            if (!externo) {
              this.errorMensaje = this.localizationService.instant(
                '::ProductDetail:NotFoundMessage'
              );
            } else {
              this.productoExternoActual = externo;
              this.producto = mapearDesdeProductoExterno(externo);
              this.verificarProductoGuardado(this.producto.codigoBarras ?? this.codigoBarrasRuta);
            }
            this.cargando = false;
            this.cdr.detectChanges();
          },
          error: err => {
            this.cargando = false;
            this.errorMensaje =
              this.extraerMensajeError(err) ||
              this.localizationService.instant('::ProductDetail:LoadErrorMessage');
            this.cdr.detectChanges();
          },
        });
      return;
    }

    if (this.productoIdRuta) {
      this.cargando = true;
      this.producto = null;

      this.cargaSub = this.productoService
        .get(this.productoIdRuta, { skipHandleError: true })
        .pipe(takeUntilDestroyed(this.destroyRef))
        .subscribe({
          next: (guardado: ProductoDto) => {
            this.productoGuardadoActual = guardado;
            this.producto = mapearDesdeProductoGuardado(guardado);
            this.cargando = false;
            this.cdr.detectChanges();
          },
          error: err => {
            this.cargando = false;
            this.errorMensaje =
              this.extraerMensajeError(err) ||
              this.localizationService.instant('::ProductDetail:LoadErrorMessage');
            this.cdr.detectChanges();
          },
        });
      return;
    }

    this.cargando = false;
    this.producto = null;
    this.errorMensaje = this.localizationService.instant('::ProductDetail:NotFoundMessage');
    this.cdr.detectChanges();
  }

  private verificarProductoGuardado(codigoBarras: string | null): void {
    this.verificacionGuardadoSub?.unsubscribe();

    const codigoLimpio = codigoBarras?.trim();
    if (!codigoLimpio || !this.productoExternoActual) {
      this.estadoGuardado = 'no-verificado';
      return;
    }

    const externoSnapshot = this.productoExternoActual;
    this.estadoGuardado = 'verificando';

    this.verificacionGuardadoSub = this.productoService
      .findByBarcode(codigoLimpio, { skipHandleError: true })
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (guardado: ProductoDto | null) => {
          if (!guardado || !guardado.id) {
            this.productoGuardadoActual = null;
            this.diferenciasModal = [];
            this.estadoGuardado = 'no-existe';
            this.cdr.detectChanges();
            return;
          }

          this.productoGuardadoActual = guardado;
          const diferencias = compararProductoConExterno(guardado, externoSnapshot);
          this.diferenciasModal = diferencias;
          this.estadoGuardado = diferencias.length === 0 ? 'al-dia' : 'desactualizado';
          this.cdr.detectChanges();
        },
        error: () => {
          // Degradación silenciosa: si falla la consulta interna no bloqueamos la vista externa
          this.productoGuardadoActual = null;
          this.diferenciasModal = [];
          this.estadoGuardado = 'no-verificado';
          this.cdr.detectChanges();
        },
      });
  }

  private resetearEstadoActualizacion(): void {
    this.verificacionGuardadoSub?.unsubscribe();
    this.busquedaActualizacionSub?.unsubscribe();
    this.estadoGuardado = 'no-verificado';
    this.productoExternoActual = null;
    this.productoGuardadoActual = null;
    this.diferenciasModal = [];
    this.modalActualizacionAbierto = false;
    this.buscandoActualizaciones = false;
    this.actualizandoProducto = false;
  }

  private leerProductoExternoDesdeState(codigoBarras: string): ExternalProductDto | null {
    const state = window.history.state as { productoExterno?: ExternalProductDto } | null;
    const candidato = state?.productoExterno;
    if (!candidato || !candidato.advertencia) {
      return null;
    }
    if (candidato.codigoBarras && candidato.codigoBarras.trim() !== codigoBarras) {
      return null;
    }
    return candidato;
  }

  private extraerMensajeError(err: unknown): string | null {
    const e = err as {
      error?: {
        error?: { code?: string; message?: string; data?: Record<string, unknown> };
        message?: string;
      };
    } | null;
    const backendError = e?.error?.error;
    const code = backendError?.code;

    if (code) {
      const localizedByCode = this.localizationService.instant(`::${code}`);
      const isResolved =
        localizedByCode &&
        localizedByCode !== `::${code}` &&
        localizedByCode !== code;

      if (isResolved) {
        const interpolated = this.interpolarParametros(localizedByCode, backendError?.data);
        if (!/\{[^}]+\}/.test(interpolated)) {
          return interpolated;
        }
      }
    }

    const mensaje = backendError?.message || e?.error?.message;
    return typeof mensaje === 'string' && mensaje.trim().length > 0 ? mensaje.trim() : null;
  }

  private interpolarParametros(texto: string, data?: Record<string, unknown>): string {
    if (!data) {
      return texto;
    }
    return texto.replace(/\{([^}]+)\}/g, (match, key: string) =>
      data[key] !== undefined && data[key] !== null ? String(data[key]) : match
    );
  }
}
