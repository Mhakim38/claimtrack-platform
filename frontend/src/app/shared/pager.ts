import { Component, computed, input, output } from '@angular/core';

/** [Previous] Page 1 of 3 (48 claims) [Next]. Hidden when everything fits on one page. */
@Component({
  selector: 'ct-pager',
  template: `
    <!-- Also shown past page 1 when it is empty (rows assigned away), so the user can go back. -->
    @if (totalCount() > pageSize() || page() > 1) {
      <nav class="pager" aria-label="Pages">
        <button type="button" class="btn" [disabled]="page() <= 1" (click)="go.emit(page() - 1)">Previous</button>
        <span>Page {{ page() }} of {{ pages() }} ({{ totalCount() }} claims)</span>
        <button type="button" class="btn" [disabled]="page() >= pages()" (click)="go.emit(page() + 1)">Next</button>
      </nav>
    }
  `,
})
export class Pager {
  readonly page = input.required<number>();
  readonly pageSize = input.required<number>();
  readonly totalCount = input.required<number>();
  readonly go = output<number>();
  protected readonly pages = computed(() => Math.max(1, Math.ceil(this.totalCount() / this.pageSize())));
}
