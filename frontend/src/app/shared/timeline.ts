import { Component, input } from '@angular/core';
import { HistoryEntry } from '../core/api.models';
import { DateTimePipe, EventLabelPipe } from './pipes';

/** Claim history, oldest first, as the API sends it. Renders whatever arrives (claimants never get reserve events). */
@Component({
  selector: 'ct-timeline',
  imports: [DateTimePipe, EventLabelPipe],
  template: `
    @if (history().length === 0) {
      <p class="hint">No history yet.</p>
    } @else {
      <ol class="timeline">
        @for (h of history(); track $index) {
          <li>
            <div class="when hint">{{ h.occurredAt | ctDateTime }}</div>
            <div><strong>{{ h.type | eventLabel }}</strong>
              @if (showActor()) { <span class="hint"> by {{ h.actorName }}</span> }
            </div>
            @if (h.detail) { <div class="detail">{{ h.detail }}</div> }
          </li>
        }
      </ol>
    }
  `,
  styles: `
    .timeline { list-style: none; margin: 0; padding: 0 0 0 var(--ct-space-4); border-left: 2px solid var(--ct-border); }
    li { padding: 0 0 var(--ct-space-3); }
    li:last-child { padding-bottom: 0; }
    .detail { color: var(--ct-muted); font-size: var(--ct-text-sm); }
  `,
})
export class Timeline {
  readonly history = input.required<HistoryEntry[]>();
  readonly showActor = input(true);
}
