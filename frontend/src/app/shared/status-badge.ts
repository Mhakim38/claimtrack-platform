import { Component, input } from '@angular/core';
import { ClaimStatus } from '../core/api.models';
import { StatusLabelPipe } from './pipes';

/** Status as text on a tinted pill; colour is never the only signal. */
@Component({
  selector: 'ct-status-badge',
  imports: [StatusLabelPipe],
  template: `<span class="badge" [attr.data-status]="status()">{{ status() | statusLabel }}</span>`,
})
export class StatusBadge {
  readonly status = input.required<ClaimStatus>();
}
