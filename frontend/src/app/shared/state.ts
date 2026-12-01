import { Component, input, output } from '@angular/core';
import { Problem } from '../core/api.models';

/** First-load states: loading box, error banner with Retry, or an empty message (projected content). */
@Component({
  selector: 'ct-state',
  template: `
    @if (loading()) {
      <div class="card loading">{{ loadingText() }}</div>
    } @else if (error(); as e) {
      <div class="banner banner-error" role="alert">
        <p><strong>{{ e.title }}</strong></p>
        @if (e.detail) { <p>{{ e.detail }}</p> }
        <button type="button" class="btn btn-sm" (click)="retry.emit()">Retry</button>
      </div>
    } @else if (empty()) {
      <div class="card"><ng-content /></div>
    }
  `,
  styles: `.loading { color: var(--ct-muted); }`,
})
export class State {
  readonly loading = input(false);
  readonly loadingText = input('Loading...');
  readonly error = input<Problem | null>(null);
  readonly empty = input(false);
  readonly retry = output<void>();
}
