import { ChangeDetectionStrategy, Component } from '@angular/core';
import { LocalizationPipe } from '@abp/ng.core';

@Component({
  selector: 'abp-footer',
  standalone: true,
  imports: [LocalizationPipe],
  template: `
    <div class="lpx-footbar-container end-0">
      <div class="lpx-footbar flex-column flex-md-row justify-content-between align-items-center py-2 px-3 gap-2">
        <div class="smart-pantry-disclaimers text-center text-md-start small">
          <div class="disclaimer-item mb-1 mb-md-0">
            <i class="fas fa-database me-1 text-primary"></i>
            <span>{{ '::DataAttribution' | abpLocalization }}</span>
          </div>
          <div class="disclaimer-item">
            <i class="fas fa-info-circle me-1 text-warning"></i>
            <span>{{ '::MedicalDisclaimer' | abpLocalization }}</span>
          </div>
        </div>
        <div class="lpx-footbar-copyright text-center text-md-end small flex-shrink-0">
          <span>{{ currentYear }} © </span>
          <strong>SmartPantry</strong>
        </div>
      </div>
    </div>
  `,
  styles: [
    `
      .smart-pantry-disclaimers {
        font-size: 0.825rem;
        line-height: 1.4;
        opacity: 0.85;
        flex: 1 1 auto;
        min-width: 0;
      }
      .lpx-footbar-copyright {
        white-space: nowrap;
        flex: 0 0 auto;
      }
      .disclaimer-item {
        display: inline-block;
      }
      .disclaimer-item:not(:last-child)::after {
        content: ' • ';
        margin: 0 0.5rem;
        opacity: 0.6;
      }
      @media (max-width: 1059.98px) {
        .lpx-footbar {
          flex-direction: column !important;
          align-items: center !important;
          text-align: center;
          gap: 0.35rem !important;
        }
        .smart-pantry-disclaimers,
        .lpx-footbar-copyright {
          text-align: center !important;
          width: 100%;
        }
      }
      @media (max-width: 767.98px) {
        .lpx-footbar {
          border-radius: 0 !important;
          border-left: 0 !important;
          border-right: 0 !important;
          padding: 0.75rem 1rem !important;
        }
        .disclaimer-item {
          display: block;
        }
        .disclaimer-item:not(:last-child)::after {
          display: none;
        }
      }
    `,
  ],
  changeDetection: ChangeDetectionStrategy.Eager,
})
export class FooterComponent {
  currentYear = new Date().getFullYear();
}
