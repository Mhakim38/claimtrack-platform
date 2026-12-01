import { Component, computed, input, output } from '@angular/core';
import { formatTime } from '../core/format';

/** "Updated 18:30:05 [Refresh]". Not a live region: polls are silent. */
@Component({
  selector: 'ct-refresh-stamp',
  template: `
    <div class="stamp">
      @if (pausedNote()) {
        <span class="hint">{{ pausedNote() }}</span>
      } @else if (updatedAt()) {
        <span class="hint">Updated {{ time() }}</span>
      }
      <button type="button" class="btn btn-sm" [disabled]="disabled()" (click)="refresh.emit()">Refresh</button>
    </div>
  `,
  styles: `.stamp { display: flex; align-items: center; gap: var(--ct-space-3); flex-wrap: wrap; }`,
})
export class RefreshStamp {
  readonly updatedAt = input<Date | null>(null);
  readonly disabled = input(false);
  readonly pausedNote = input<string | null>(null);
  readonly refresh = output<void>();
  protected readonly time = computed(() => {
    const d = this.updatedAt();
    return d ? formatTime(d) : '';
  });
}
