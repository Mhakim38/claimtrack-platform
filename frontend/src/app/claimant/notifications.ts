import { Component, DestroyRef, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { tap } from 'rxjs';
import { ApiService } from '../core/api.service';
import { Notification, Problem } from '../core/api.models';
import { POLL_MS, startPolling } from '../core/polling';
import { toProblem } from '../core/problem';
import { DateTimePipe } from '../shared/pipes';
import { State } from '../shared/state';

/**
 * Notifications written by the Worker from Kafka events: the visible end of the event flow.
 * A plain list: `read` is ignored (there is no mark-as-read endpoint).
 */
@Component({
  selector: 'ct-notifications',
  imports: [RouterLink, DateTimePipe, State],
  template: `
    <h1>Notifications</h1>
    <ct-state [loading]="loading()" loadingText="Loading notifications..." [error]="error()"
              [empty]="items().length === 0" (retry)="refresh.next()">
      No notifications yet. Updates about your claims appear here.
    </ct-state>
    <ul class="notes">
      @for (n of items(); track n.id) {
        <li>
          <a class="note" [routerLink]="['/my/claims', n.claimId]">
            <span>{{ n.message }}</span>
            <span class="meta hint"><span>{{ n.createdAt | ctDateTime }}</span><span class="view">View claim</span></span>
          </a>
        </li>
      }
    </ul>
  `,
  styleUrl: './claimant.css',
})
export class Notifications implements OnInit {
  private api = inject(ApiService);
  private destroyRef = inject(DestroyRef);
  protected readonly items = signal<Notification[]>([]);
  protected readonly loading = signal(true);
  protected readonly error = signal<Problem | null>(null);
  protected refresh!: { next(): void };

  ngOnInit(): void {
    this.refresh = startPolling(POLL_MS.notifications, () => this.fetch(), this.destroyRef);
  }

  private fetch() {
    return this.api.notifications().pipe(
      tap({
        next: (items) => {
          this.items.set(items);
          this.loading.set(false);
          this.error.set(null);
        },
        // Only the first load shows an error; later polls keep the list on screen.
        error: (err) => {
          if (this.loading()) this.error.set(toProblem(err));
          this.loading.set(false);
        },
      }),
    );
  }
}
