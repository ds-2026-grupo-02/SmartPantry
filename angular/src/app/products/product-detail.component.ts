import { ChangeDetectorRef, Component, OnInit, inject } from '@angular/core';
import { CommonModule, Location } from '@angular/common';
import { ActivatedRoute, Router } from '@angular/router';
import { LocalizationModule, LocalizationService } from '@abp/ng.core';
import { ProductoService } from '../proxy/productos/producto.service';
import { ExternalProductDto } from '../proxy/productos/models';

@Component({
  selector: 'app-product-detail',
  standalone: true,
  imports: [CommonModule, LocalizationModule],
  template: `
    <div class="container-fluid py-3">
      <div class="mb-3">
        <button type="button" class="btn btn-outline-secondary btn-sm" (click)="goBack()">
          <i class="fas fa-arrow-left me-1"></i>
          {{ '::ProductDetail:BackToSearch' | abpLocalization }}
        </button>
      </div>

      @if (isLoading) {
        <div class="card shadow-sm">
          <div class="card-body text-center py-5">
            <div class="spinner-border text-primary mb-2" role="status"></div>
            <p class="text-muted mb-0">{{ '::ProductSearch:Loading' | abpLocalization }}</p>
          </div>
        </div>
      } @else if (hasError || !product) {
        <div class="alert alert-warning mb-0">
          {{ '::ProductSearch:EmptyTitle' | abpLocalization }}
        </div>
      } @else {
        <div class="card shadow-sm">
          <div class="card-body">
            <div class="row g-4 align-items-start">
              <div class="col-12 col-md-4 text-center">
                <div class="bg-white border rounded p-3 d-flex align-items-center justify-content-center" style="min-height: 220px;">
                  @if (product.imagenUrl) {
                    <img
                      [src]="product.imagenUrl"
                      [alt]="getProductName()"
                      class="img-fluid"
                      style="max-height: 200px; object-fit: contain;"
                    />
                  } @else {
                    <i class="fas fa-image fa-3x text-secondary opacity-50"></i>
                  }
                </div>
              </div>

              <div class="col-12 col-md-8">
                <h2 class="h4 mb-1">{{ getProductName() }}</h2>
                <p class="text-muted mb-2">
                  {{ product.marca || ('::ProductSearch:WithoutBrand' | abpLocalization) }}
                  @if (product.cantidad) {
                    <span> · {{ product.cantidad }}</span>
                  }
                </p>

                <div class="d-flex flex-wrap gap-2 mb-3">
                  @if (product.codigoBarras) {
                    <span class="badge bg-light text-dark border">{{ product.codigoBarras }}</span>
                  }
                  @if (product.nutriScore) {
                    <span class="badge bg-info text-dark">Nutri-Score {{ product.nutriScore }}</span>
                  }
                  @if (product.nova) {
                    <span class="badge bg-secondary">NOVA {{ product.nova }}</span>
                  }
                </div>

                @if (product.categorias) {
                  <p class="small mb-2">
                    <strong>{{ '::ProductDetail:Categories' | abpLocalization }}:</strong>
                    {{ product.categorias }}
                  </p>
                }

                @if (getProductIngredients()) {
                  <p class="small mb-2">
                    <strong>{{ '::ProductDetail:Ingredients' | abpLocalization }}:</strong>
                    {{ getProductIngredients() }}
                  </p>
                }

                @if (product.alergenos) {
                  <p class="small mb-0">
                    <strong>{{ '::ProductDetail:Allergens' | abpLocalization }}:</strong>
                    {{ product.alergenos }}
                  </p>
                }
              </div>
            </div>
          </div>
        </div>
      }
    </div>
  `,
})
export class ProductDetailComponent implements OnInit {
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly location = inject(Location);
  private readonly productoService = inject(ProductoService);
  private readonly localizationService = inject(LocalizationService);
  private readonly cdr = inject(ChangeDetectorRef);

  product: ExternalProductDto | null = null;
  isLoading = false;
  hasError = false;

  ngOnInit(): void {
    const stateProduct = history.state?.product as ExternalProductDto | undefined;
    const barcode = (this.route.snapshot.paramMap.get('barcode') || '').trim();

    if (stateProduct && (!barcode || stateProduct.codigoBarras === barcode)) {
      this.product = stateProduct;
      return;
    }

    if (!barcode) {
      this.hasError = true;
      return;
    }

    this.isLoading = true;
    this.productoService.searchByBarcode({ codigoBarras: barcode }, { skipHandleError: true }).subscribe({
      next: (res) => {
        this.product = res ?? null;
        this.hasError = !this.product;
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

  getProductName(): string {
    if (!this.product) return '';
    const lang = (this.localizationService.currentLang || '').toLowerCase();
    if (lang.startsWith('en')) {
      return this.product.nombre || this.product.nombreEs || this.product.codigoBarras || '';
    }
    return this.product.nombreEs || this.product.nombre || this.product.codigoBarras || '';
  }

  getProductIngredients(): string | null {
    if (!this.product) return null;
    const lang = (this.localizationService.currentLang || '').toLowerCase();
    if (lang.startsWith('en')) {
      return this.product.ingredientesEn || this.product.ingredientes || null;
    }
    return this.product.ingredientes || this.product.ingredientesEn || null;
  }

  goBack(): void {
    if (window.history.length > 1) {
      this.location.back();
    } else {
      this.router.navigate(['/search']);
    }
  }
}
