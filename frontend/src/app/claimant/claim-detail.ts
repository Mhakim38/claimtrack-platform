import { afterNextRender, Component, computed, DestroyRef, inject, Injector, input, OnInit, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { ClaimStatus, Problem } from '../core/api.models';
import { ClaimPage } from '../core/claim-page';
import { takeFlash } from '../core/flash';
import { formatTime, statusLabel } from '../core/format';
import { fieldError, toProblem } from '../core/problem';
import { Banner } from '../shared/banner';
import { DatePipe, DateTimePipe, MoneyPipe } from '../shared/pipes';
import { RefreshStamp } from '../shared/refresh-stamp';
import { State } from '../shared/state';
import { StatusBadge } from '../shared/status-badge';
import { Timeline } from '../shared/timeline';

const STEPS: { status: ClaimStatus; label: string }[] = [
  { status: 'Submitted', label: 'Submitted' },
  { status: 'UnderReview', label: 'Under review' },
  { status: 'Approved', label: 'Approved' },
  { status: 'Settled', label: 'Settled' },
];

/**
 * Claimant's view of one claim. Order matters on phones: action, decision, progress, details.
 * The API never sends the reserve to claimants, so nothing is filtered here.
 */
@Component({
  selector: 'ct-claim-detail',
  imports: [FormsModule, RouterLink, StatusBadge, MoneyPipe, DatePipe, DateTimePipe, Timeline, RefreshStamp, Banner, State],
  templateUrl: './claim-detail.html',
  styleUrls: ['./claimant.css', './claim-detail.css'],
})
export class ClaimDetail implements OnInit {
  readonly id = input.required<string>();
  private api = inject(ApiService);
  /** For focus moves that must wait until the change is on screen. */
  private injector = inject(Injector);
  private destroyRef = inject(DestroyRef);

  protected readonly page: ClaimPage = new ClaimPage(this.api, () => this.id(), this.destroyRef, () => this.editing(), (prev, next) => {
      if (prev && prev.status !== next.status) this.statusAnnouncement.set(`Status changed to ${statusLabel(next.status)}.`);
    });
  protected readonly claim = this.page.claim;

  protected readonly steps = STEPS;
  protected answer = signal('');
  protected readonly sending = signal(false);
  protected readonly flash = signal<string | null>(takeFlash());
  protected readonly conflict = signal<Problem | null>(null);
  protected readonly answerError = signal<string | null>(null);
  protected readonly unsentText = signal<string | null>(null);
  /** Whether the reload after a failed answer worked; the banner only claims it did when it did. */
  protected readonly reloaded = signal<boolean | null>(null); // null while the reload is in flight
  protected readonly statusAnnouncement = signal('');
  private conflictBanner = viewChild<Banner>('conflictBanner');
  private flashBanner = viewChild<Banner>('flashBanner');

  /** Editing = the claimant has typed an answer. Polling pauses so it is never overwritten. */
  protected readonly editing = computed(() => this.answer().trim().length > 0);

  /** Answerable only while awaiting information: a rejected claim can still carry an Open request. */
  protected readonly openRequest = computed(() => {
    const c = this.claim();
    if (c?.status !== 'AwaitingInformation') return null;
    return c.informationRequests.find((r) => r.status === 'Open') ?? null;
  });
  protected readonly answered = computed(() => this.claim()?.informationRequests.filter((r) => r.status === 'Answered') ?? []);
  protected readonly currentStep = computed(() => {
    const status = this.claim()?.status;
    return status === 'AwaitingInformation' ? 'UnderReview' : status;
  });

  ngOnInit(): void {
    this.page.start();
  }

  protected stepState(status: ClaimStatus): 'done' | 'current' | 'todo' {
    const order = STEPS.map((s) => s.status);
    const current = order.indexOf(this.currentStep() as ClaimStatus);
    const index = order.indexOf(status);
    if (index < current) return 'done';
    return index === current ? 'current' : 'todo';
  }

  protected lastGoodTime(): string {
    const d = this.page.updatedAt();
    return d ? formatTime(d) : '';
  }

  sendAnswer(requestId: string): void {
    if (this.sending()) return; // no second answer while the first is in flight
    const text = this.answer().trim();
    this.answerError.set(null);
    if (!text) {
      this.answerError.set('Enter your answer.');
      return;
    }
    this.sending.set(true);
    this.api.answer(this.id(), requestId, text).subscribe({
      next: (claim) => {
        this.sending.set(false);
        this.answer.set('');
        this.conflict.set(null);
        this.unsentText.set(null);
        this.page.accept(claim);
        this.flash.set('Answer sent.');
        afterNextRender(() => this.flashBanner()?.focus(), { injector: this.injector });
      },
      error: (err) => {
        this.sending.set(false);
        const problem = toProblem(err);
        if (problem.status === 422) {
          this.answerError.set(fieldError(problem, 'response') ?? problem.detail ?? problem.title);
          return;
        }
        // 409, 5xx or network: never retry; reload and explain.
        this.conflict.set(problem);
        this.reloaded.set(null);
        this.page.reload().subscribe({
          next: (claim) => {
            this.reloaded.set(true);
            if (claim.status !== 'AwaitingInformation' || !claim.informationRequests.some((r) => r.status === 'Open')) {
              this.unsentText.set(text);
              this.answer.set('');
            }
          },
          error: () => this.reloaded.set(false),
        });
        afterNextRender(() => this.conflictBanner()?.focus(), { injector: this.injector });
      },
    });
  }

  protected isServerProblem(p: Problem): boolean {
    return p.status === 0 || p.status >= 500;
  }
}
