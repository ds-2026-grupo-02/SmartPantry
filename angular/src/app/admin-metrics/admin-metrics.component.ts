import { ChangeDetectorRef, Component, OnInit, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormBuilder, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { LocalizationModule } from '@abp/ng.core';
import { MetricasCatalogoExternoService } from '../proxy/metricas/metricas-catalogo-externo.service';
import {
  GetMetricasCatalogoExternoInput,
  MetricasCatalogoExternoDto,
} from '../proxy/metricas/models';
import { TipoOperacionCatalogoExterno } from '../proxy/catalogo-externo/tipo-operacion-catalogo-externo.enum';

interface TarjetaMetrica {
  clave: string;
  valor: number;
  estilo: 'primary' | 'success' | 'secondary' | 'danger' | 'warning' | 'info';
  unidad?: string;
}

interface OpcionOperacion {
  nombre: string;
  valor: number;
}

@Component({
  selector: 'app-admin-metrics',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, LocalizationModule],
  templateUrl: './admin-metrics.component.html',
  styleUrls: ['./admin-metrics.component.scss'],
})
export class AdminMetricsComponent implements OnInit {
  private fb = inject(FormBuilder);
  private metricasService = inject(MetricasCatalogoExternoService);
  private cdr = inject(ChangeDetectorRef);

  form!: FormGroup;

  metricas: MetricasCatalogoExternoDto | null = null;
  tarjetas: TarjetaMetrica[] = [];

  isLoading = false;
  hasError = false;
  errorKey = '::Metrics:Error:Load';
  esErrorDePermiso = false;
  filtroError: string | null = null;

  // Filtros que se aplicaron la última vez: son los que usa "Recargar".
  filtrosAplicados: GetMetricasCatalogoExternoInput = {};

  readonly operaciones: OpcionOperacion[] = Object.keys(TipoOperacionCatalogoExterno)
    .filter(clave => isNaN(Number(clave)))
    .map(clave => ({
      nombre: clave,
      valor: (TipoOperacionCatalogoExterno as unknown as Record<string, number>)[clave],
    }));

  get estaVacio(): boolean {
    return (this.metricas?.totalLlamadas ?? 0) === 0;
  }

  ngOnInit(): void {
    this.buildForm();
    this.cargar();
  }

  buildForm(): void {
    this.form = this.fb.group({
      desde: [''],
      hasta: [''],
      tipoOperacion: [null as number | null],
    });
  }

  aplicarFiltros(): void {
    const filtros = this.construirFiltros();
    if (!filtros) {
      return;
    }

    this.filtrosAplicados = filtros;
    this.cargar();
  }

  limpiarFiltros(): void {
    this.form.reset({ desde: '', hasta: '', tipoOperacion: null });
    this.filtroError = null;
    this.filtrosAplicados = {};
    this.cargar();
  }

  recargar(): void {
    this.cargar();
  }

  cargar(): void {
    this.isLoading = true;
    this.hasError = false;
    this.esErrorDePermiso = false;

    this.metricasService.getResumen(this.filtrosAplicados, { skipHandleError: true }).subscribe({
      next: (dto: MetricasCatalogoExternoDto) => {
        this.isLoading = false;
        this.asignarMetricas(dto);
        this.cdr.markForCheck();
      },
      error: (err: any) => {
        this.isLoading = false;
        this.hasError = true;
        this.esErrorDePermiso = err?.status === 401 || err?.status === 403;
        this.errorKey = this.esErrorDePermiso
          ? '::Metrics:Error:Forbidden'
          : '::Metrics:Error:Load';
        this.cdr.markForCheck();
      },
    });
  }

  etiquetaOperacion(operacion: TipoOperacionCatalogoExterno | undefined): string {
    if (operacion === undefined || operacion === null) {
      return '-';
    }
    return TipoOperacionCatalogoExterno[operacion] ?? String(operacion);
  }

  private asignarMetricas(dto: MetricasCatalogoExternoDto): void {
    this.metricas = dto;
    this.tarjetas = [
      { clave: 'Total', valor: dto?.totalLlamadas ?? 0, estilo: 'primary' },
      { clave: 'Success', valor: dto?.llamadasExitosas ?? 0, estilo: 'success' },
      { clave: 'NotFound', valor: dto?.llamadasNoEncontradas ?? 0, estilo: 'secondary' },
      { clave: 'Errors', valor: dto?.llamadasError ?? 0, estilo: 'danger' },
      { clave: 'RateLimit', valor: dto?.llamadasRateLimited ?? 0, estilo: 'warning' },
      { clave: 'Timeouts', valor: dto?.llamadasTimeout ?? 0, estilo: 'warning' },
      { clave: 'AvgDuration', valor: dto?.latenciaPromedioMs ?? 0, estilo: 'info', unidad: 'ms' },
    ];
  }

  private construirFiltros(): GetMetricasCatalogoExternoInput | null {
    this.filtroError = null;

    const { desde, hasta, tipoOperacion } = this.form.value as {
      desde: string;
      hasta: string;
      tipoOperacion: number | null;
    };

    // Las fechas 'YYYY-MM-DD' se comparan bien como texto.
    if (desde && hasta && desde > hasta) {
      this.filtroError = '::Metrics:Validation:InvalidRange';
      return null;
    }

    const filtros: GetMetricasCatalogoExternoInput = {};

    // Los filtros se envían en UTC: desde = inicio del día, hasta = fin del día.
    if (desde) {
      filtros.fechaDesdeUtc = `${desde}T00:00:00Z`;
    }
    if (hasta) {
      filtros.fechaHastaUtc = `${hasta}T23:59:59Z`;
    }
    if (tipoOperacion !== null && tipoOperacion !== undefined) {
      filtros.tipoOperacion = tipoOperacion;
    }

    return filtros;
  }
}
