import { ChangeDetectorRef, Component, OnDestroy, inject } from '@angular/core';
import { CommonModule } from '@angular/common';
import {
  AbstractControl,
  FormBuilder,
  FormGroup,
  ReactiveFormsModule,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { Router } from '@angular/router';
import { LocalizationModule, LocalizationService } from '@abp/ng.core';
import { Subscription } from 'rxjs';
import { ProductoService } from '../proxy/productos/producto.service';
import { ExternalProductDto } from '../proxy/productos/models';

export type SearchMode = 'barcode' | 'text';
export type SearchViewState = 'idle' | 'loading' | 'results' | 'empty' | 'error';

export function noSoloEspaciosSearchValidator(control: AbstractControl): ValidationErrors | null {
  const value = control.value;
  if (typeof value === 'string' && value.length > 0 && value.trim().length === 0) {
    return { soloEspacios: true };
  }
  return null;
}

@Component({
  selector: 'app-product-search',
  standalone: true,
  imports: [CommonModule, ReactiveFormsModule, LocalizationModule],
  templateUrl: './product-search.component.html',
  styleUrls: ['./product-search.component.scss'],
})
export class ProductSearchComponent implements OnDestroy {
  private readonly fb = inject(FormBuilder);
  private readonly productoService = inject(ProductoService);
  private readonly localizationService = inject(LocalizationService);
  private readonly router = inject(Router);
  private readonly cdr = inject(ChangeDetectorRef);

  readonly pageSize = 12;

  mode: SearchMode = 'text';
  state: SearchViewState = 'idle';
  errorMessage: string | null = null;

  results: ExternalProductDto[] = [];
  totalResultados = 0;
  paginaActual = 1;
  totalPaginas = 0;

  private lastSearchedText = '';
  private searchSub?: Subscription;
  private readonly imageStates = new Map<string, 'loaded' | 'error'>();

  form: FormGroup = this.fb.group({
    barcode: [''],
    text: ['', [Validators.required, noSoloEspaciosSearchValidator, Validators.maxLength(200)]],
  });

  private lastExecutedSearch: (() => void) | null = null;

  ngOnDestroy(): void {
    this.searchSub?.unsubscribe();
  }

  get activeControl(): AbstractControl {
    return this.mode === 'barcode' ? this.form.controls['barcode'] : this.form.controls['text'];
  }

  setMode(newMode: SearchMode): void {
    if (this.mode === newMode || this.state === 'loading') {
      return;
    }

    this.mode = newMode;
    this.errorMessage = null;
    this.state = 'idle';
    this.results = [];
    this.totalResultados = 0;
    this.paginaActual = 1;
    this.totalPaginas = 0;
    this.lastExecutedSearch = null;
    this.lastSearchedText = '';
    this.imageStates.clear();

    const barcodeCtrl = this.form.controls['barcode'];
    const textCtrl = this.form.controls['text'];

    if (newMode === 'barcode') {
      textCtrl.clearValidators();
      barcodeCtrl.setValidators([Validators.required, Validators.pattern(/^\s*\d{8,14}\s*$/)]);
    } else {
      barcodeCtrl.clearValidators();
      textCtrl.setValidators([
        Validators.required,
        noSoloEspaciosSearchValidator,
        Validators.maxLength(200),
      ]);
    }

    barcodeCtrl.updateValueAndValidity();
    textCtrl.updateValueAndValidity();
  }

  onSubmit(): void {
    if (this.state === 'loading') return;

    const ctrl = this.activeControl;
    ctrl.markAsTouched();
    if (ctrl.invalid) {
      return;
    }

    if (this.mode === 'barcode') {
      const barcode = (this.form.value.barcode || '').trim();
      this.executeBarcodeSearch(barcode);
    } else {
      const text = (this.form.value.text || '').trim();
      this.lastSearchedText = text;
      this.executeTextSearch(text, 1);
    }
  }

  retry(): void {
    if (this.lastExecutedSearch) {
      this.lastExecutedSearch();
    } else {
      this.onSubmit();
    }
  }

  clear(): void {
    this.searchSub?.unsubscribe();
    this.form.reset({ barcode: '', text: '' });
    this.results = [];
    this.totalResultados = 0;
    this.paginaActual = 1;
    this.totalPaginas = 0;
    this.errorMessage = null;
    this.state = 'idle';
    this.lastExecutedSearch = null;
    this.lastSearchedText = '';
    this.imageStates.clear();
  }

  goToPage(page: number): void {
    if (page < 1 || page > this.totalPaginas || page === this.paginaActual || this.state === 'loading') {
      return;
    }

    if (!this.lastSearchedText) {
      return;
    }

    this.executeTextSearch(this.lastSearchedText, page);
  }

  hasBarcode(product: ExternalProductDto): boolean {
    return Boolean(product.codigoBarras?.trim());
  }

  getImageUrl(product: ExternalProductDto): string | null {
    const url = product.imagenUrl?.trim();
    return url ? url : null;
  }

  private getImageKey(product: ExternalProductDto, index: number): string {
    const barcode = (product.codigoBarras ?? '').trim();
    const url = this.getImageUrl(product) ?? '';
    return `${index}::${barcode}::${url}`;
  }

  isImageLoading(product: ExternalProductDto, index: number): boolean {
    return (
      Boolean(this.getImageUrl(product)) &&
      !this.imageStates.has(this.getImageKey(product, index))
    );
  }

  isImageError(product: ExternalProductDto, index: number): boolean {
    return (
      !this.getImageUrl(product) ||
      this.imageStates.get(this.getImageKey(product, index)) === 'error'
    );
  }

  onImageLoad(product: ExternalProductDto, index: number): void {
    this.imageStates.set(this.getImageKey(product, index), 'loaded');
  }

  onImageError(product: ExternalProductDto, index: number): void {
    this.imageStates.set(this.getImageKey(product, index), 'error');
  }

  viewProductDetail(product: ExternalProductDto): void {
    const barcode = (product.codigoBarras || '').trim();
    if (!barcode) {
      return;
    }

    this.router.navigate(['/products/external', barcode], {
      state: { productoExterno: product },
    });
  }

  getProductName(product: ExternalProductDto): string {
    const lang = (this.localizationService.currentLang || '').toLowerCase();
    if (lang.startsWith('en')) {
      return product.nombre || product.nombreEs || product.codigoBarras || '';
    }
    return product.nombreEs || product.nombre || product.codigoBarras || '';
  }

  getNutriScoreClase(nutriScore?: string | null): string {
    switch (nutriScore?.trim().toUpperCase()) {
      case 'A':
        return 'nutriscore-a';
      case 'B':
        return 'nutriscore-b';
      case 'C':
        return 'nutriscore-c';
      case 'D':
        return 'nutriscore-d';
      case 'E':
        return 'nutriscore-e';
      default:
        return 'indicador-sin-datos';
    }
  }

  getNovaClase(nova?: number | null): string {
    switch (nova) {
      case 1:
        return 'nova-1';
      case 2:
        return 'nova-2';
      case 3:
        return 'nova-3';
      case 4:
        return 'nova-4';
      default:
        return 'indicador-sin-datos';
    }
  }

  private executeBarcodeSearch(barcode: string): void {
    this.searchSub?.unsubscribe();
    this.lastExecutedSearch = () => this.executeBarcodeSearch(barcode);
    this.state = 'loading';
    this.errorMessage = null;
    this.imageStates.clear();

    this.searchSub = this.productoService
      .searchByBarcode({ codigoBarras: barcode }, { skipHandleError: true })
      .subscribe({
        next: (product) => {
          if (!product) {
            this.results = [];
            this.state = 'empty';
            this.cdr.detectChanges();
            return;
          }

          this.results = [product];
          this.totalResultados = 1;
          this.paginaActual = 1;
          this.totalPaginas = 1;
          this.state = 'results';
          this.cdr.detectChanges();

          this.viewProductDetail(product);
        },
        error: (err) => {
          this.handleSearchError(err);
        },
      });
  }

  private executeTextSearch(texto: string, pagina: number): void {
    this.searchSub?.unsubscribe();
    this.lastExecutedSearch = () => this.executeTextSearch(texto, pagina);
    this.state = 'loading';
    this.errorMessage = null;
    this.imageStates.clear();

    const currentLang = (this.localizationService.currentLang || '').toLowerCase();
    const idiomas = currentLang.startsWith('en') ? ['en', 'es'] : ['es', 'en'];

    const maxPaginaPermitida = Math.floor(10000 / this.pageSize);
    const paginaSegura = Math.min(pagina, maxPaginaPermitida);

    this.searchSub = this.productoService
      .searchByText(
        {
          texto,
          pagina: paginaSegura,
          tamanioPagina: this.pageSize,
          idiomas,
        },
        { skipHandleError: true }
      )
      .subscribe({
        next: (response) => {
          const items = response?.items ?? [];
          this.results = items;
          this.totalResultados = response?.totalResultados ?? items.length;
          this.paginaActual = response?.pagina ?? paginaSegura;

          const rawTotalPaginas = response?.totalPaginas ?? (items.length > 0 ? 1 : 0);
          this.totalPaginas = Math.min(rawTotalPaginas, maxPaginaPermitida);

          this.state = items.length === 0 ? 'empty' : 'results';
          this.cdr.detectChanges();
        },
        error: (err) => {
          this.handleSearchError(err);
        },
      });
  }

  private handleSearchError(err: any): void {
    const backendError = err?.error?.error;
    const code: string | undefined = backendError?.code;
    const message: string | undefined = backendError?.message;

    if (code === 'SmartPantry:ProductoNoEncontradoCatalogoExterno') {
      this.results = [];
      this.state = 'empty';
      this.cdr.detectChanges();
      return;
    }

    let resolvedMessage: string | undefined;
    if (code) {
      const localizedByCode = this.localizationService.instant(`::${code}`);
      const isResolved =
        localizedByCode &&
        localizedByCode !== `::${code}` &&
        localizedByCode !== code;

      if (isResolved) {
        const interpolated = this.interpolarParametros(localizedByCode, backendError?.data);
        if (!/\{[^}]+\}/.test(interpolated)) {
          resolvedMessage = interpolated;
        }
      }
    }

    this.errorMessage =
      resolvedMessage ||
      message ||
      this.localizationService.instant('::ProductSearch:ErrorGeneric');

    this.state = 'error';
    this.cdr.detectChanges();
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
