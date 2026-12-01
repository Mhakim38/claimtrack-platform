import { Component, OnInit, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { ClaimListItem, Paged, Problem } from '../core/api.models';
import { toProblem } from '../core/problem';
import { Pager } from '../shared/pager';
import { DatePipe, MoneyPipe } from '../shared/pipes';
import { State } from '../shared/state';
import { StatusBadge } from '../shared/status-badge';

/** The claimant's own claims as cards, newest first (API order). */
@Component({
  selector: 'ct-my-claims',
  imports: [RouterLink, StatusBadge, MoneyPipe, DatePipe, State, Pager],
  templateUrl: './my-claims.html',
  styleUrl: './claimant.css',
})
export class MyClaims implements OnInit {
  private api = inject(ApiService);
  protected readonly data = signal<Paged<ClaimListItem> | null>(null);
  protected readonly loading = signal(true);
  protected readonly error = signal<Problem | null>(null);
  private page = 1;

  ngOnInit(): void {
    this.load();
  }

  load(page = this.page): void {
    this.page = page;
    this.error.set(null);
    this.api.claims({ page }).subscribe({
      next: (data) => {
        this.data.set(data);
        this.loading.set(false);
      },
      error: (err) => {
        this.error.set(toProblem(err));
        this.loading.set(false);
      },
    });
  }
}
