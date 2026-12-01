import { Component, ElementRef, input, output, viewChild } from '@angular/core';

/**
 * Error, action or info banner. Errors are announced with role="alert", others with role="status".
 * `focus()` lets a page move keyboard focus to it (tabindex="-1").
 */
@Component({
  selector: 'ct-banner',
  template: `
    <div #box [class]="'banner banner-' + kind()" [attr.role]="kind() === 'error' ? 'alert' : 'status'" tabindex="-1">
      <ng-content />
      @if (dismissible()) {
        <div class="btn-row end">
          <button type="button" class="btn btn-sm" (click)="dismissed.emit()">Dismiss</button>
        </div>
      }
    </div>
  `,
  styles: `.end { justify-content: flex-end; margin-top: var(--ct-space-2); } :host ::ng-deep p:last-child { margin-bottom: 0; }`,
})
export class Banner {
  readonly kind = input<'error' | 'action' | 'info'>('info');
  readonly dismissible = input(false);
  readonly dismissed = output<void>();
  private box = viewChild.required<ElementRef<HTMLElement>>('box');

  focus(): void {
    const el = this.box().nativeElement;
    el.scrollIntoView({ block: 'nearest' });
    el.focus();
  }
}
