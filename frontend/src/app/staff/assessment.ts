import { afterNextRender, Component, computed, DestroyRef, inject, Injector, input, OnInit, signal, viewChild } from '@angular/core';
import { NgTemplateOutlet } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { ApiService } from '../core/api.service';
import { ClaimDetail, Problem } from '../core/api.models';
import { ClaimPage } from '../core/claim-page';
import { takeFlash } from '../core/flash';
import { formatMoney, formatTime } from '../core/format';
import { fieldError, toProblem } from '../core/problem';
import { SessionService } from '../core/session.service';
import { Banner } from '../shared/banner';
import { DatePipe, DateTimePipe, MoneyPipe } from '../shared/pipes';
import { RefreshStamp } from '../shared/refresh-stamp';
import { State } from '../shared/state';
import { StatusBadge } from '../shared/status-badge';
import { Timeline } from '../shared/timeline';

type Action = 'assign' | 'reserve' | 'approve' | 'ask' | 'settle' | 'reject';
type Confirmable = 'approve' | 'settle' | 'reject';

/**
 * Officer assessment of one claim: facts on the left, the actions valid right now on the right.
 * Every action sends If-Match with the version on screen; a 409 reloads the claim and explains.
 */
@Component({
  selector: 'ct-assessment',
  imports: [FormsModule, NgTemplateOutlet, RouterLink, StatusBadge, MoneyPipe, DatePipe, DateTimePipe, Timeline, RefreshStamp, Banner, State],
  templateUrl: './assessment.html',
  styleUrl: './assessment.css',
})
export class Assessment implements OnInit {
  readonly id = input.required<string>();
  private api = inject(ApiService);
  /** For focus moves that must wait until the change is on screen. */
  private injector = inject(Injector);
  private session = inject(SessionService);
  private destroyRef = inject(DestroyRef);

  protected readonly page: ClaimPage = new ClaimPage(this.api, () => this.id(), this.destroyRef, () => this.editing(), (prev, next) => {
      // Unedited reserve takes the new server value, so the prefill is never stale.
      if (!prev || this.reserve() === amountText(prev.reserveAmount)) this.reserve.set(amountText(next.reserveAmount));
    });
  protected readonly claim = this.page.claim;


  // Action form values. Reserve is prefilled from the server; the others start empty.
  protected readonly reserve = signal('');
  protected readonly approveAmount = signal('');
  protected readonly question = signal('');
  protected readonly reason = signal('');

  protected readonly confirming = signal<Confirmable | null>(null);
  protected readonly busy = signal<Action | null>(null);
  protected readonly flash = signal<string | null>(takeFlash());
  protected readonly failure = signal<Problem | null>(null);
  protected readonly unsentText = signal<string | null>(null);
  /** Whether the reload after a failed action worked; the banner only claims it did when it did. */
  protected readonly reloaded = signal<boolean | null>(null); // null while the reload is in flight
  protected readonly errors = signal<Partial<Record<Action, string>>>({});
  private opener: HTMLElement | null = null;

  private flashBanner = viewChild<Banner>('flashBanner');
  private failureBanner = viewChild<Banner>('failureBanner');

  /** Managers are view-only. One check, so letting them act is a one-line change. */
  protected readonly canAct = computed(() => this.session.role() === 'Officer');
  protected readonly mine = computed(() => this.claim()?.assignedOfficerId === this.session.user()?.id);

  /** Which actions to show, from status + ownership (the API remains the authority). */
  protected readonly available = computed(() => {
    const c = this.claim();
    const none = { assign: false, reserve: false, approve: false, ask: false, settle: false, reject: false };
    if (!c || !this.canAct()) return none;
    const mine = this.mine();
    switch (c.status) {
      case 'Submitted':
        return { ...none, assign: !c.assignedOfficerId, reject: !c.assignedOfficerId || mine };
      case 'UnderReview':
        return mine ? { ...none, reserve: true, approve: true, ask: true, reject: true } : none;
      case 'AwaitingInformation':
        return mine ? { ...none, reserve: true, reject: true } : none;
      case 'Approved':
        return mine ? { ...none, settle: true } : none;
      default:
        return none;
    }
  });
  protected readonly anyAction = computed(() => Object.values(this.available()).some(Boolean));
  protected readonly closed = computed(() => ['Settled', 'Rejected'].includes(this.claim()?.status ?? ''));

  /**
   * Editing = a visible action form differs from the server value, or a confirm is open. Polling pauses.
   * Only forms on screen count, so text left in a form that disappeared can't pause polling forever.
   */
  protected readonly editing = computed(() => {
    const c = this.claim();
    const a = this.available();
    return (
      this.confirming() !== null ||
      (a.reserve && c !== null && this.reserve() !== amountText(c.reserveAmount)) ||
      (a.approve && this.approveAmount().trim() !== '') ||
      (a.ask && this.question().trim() !== '') ||
      (a.reject && this.reason().trim() !== '')
    );
  });

  ngOnInit(): void {
    this.page.start();
  }

  // ---- Confirm (inline, no browser dialog) --------------------------------------------------

  protected confirmText(action: Confirmable, c: ClaimDetail): string {
    switch (action) {
      case 'approve':
        return `Approve ${formatMoney(Number(this.approveAmount()), c.currency)}? This cannot be undone.`;
      case 'settle':
        return `Mark as settled for ${formatMoney(c.approvedAmount, c.currency)}? This cannot be undone.`;
      case 'reject':
        return 'Reject this claim? This cannot be undone.';
    }
  }

  protected openConfirm(action: Confirmable, event: Event): void {
    if (!this.validate(action)) return;
    this.opener = event.target as HTMLElement;
    this.confirming.set(action);
    afterNextRender(() => (document.getElementById('confirm-btn') as HTMLElement | null)?.focus(), { injector: this.injector });
  }

  protected cancelConfirm(): void {
    const action = this.confirming();
    this.confirming.set(null);
    afterNextRender(() => (this.opener?.isConnected ? this.opener : document.getElementById(`${action}-btn`))?.focus(), { injector: this.injector });
  }

  protected confirm(): void {
    const action = this.confirming();
    if (action === 'approve') this.approve();
    if (action === 'settle') this.settle();
    if (action === 'reject') this.reject();
  }

  // ---- Inline checks (the API checks again) ------------------------------------------------

  protected validate(action: Action): boolean {
    const c = this.claim()!;
    let message: string | null = null;
    if (action === 'reserve') {
      const n = parseAmount(this.reserve());
      if (n === null || n < 0) message = 'Enter a reserve of 0 or more, with at most 2 decimals.';
      else if (n > c.sumInsured) message = `The reserve cannot be more than the sum insured (${formatMoney(c.sumInsured, c.currency)}).`;
    }
    if (action === 'approve') {
      const n = parseAmount(this.approveAmount());
      if (n === null || n <= 0) message = 'Enter an amount greater than 0, with at most 2 decimals.';
      else if (n > c.sumInsured) message = `The amount cannot be more than the sum insured (${formatMoney(c.sumInsured, c.currency)}).`;
    }
    if (action === 'ask' && !this.question().trim()) message = 'Enter a question for the claimant.';
    if (action === 'reject' && !this.reason().trim()) message = 'Enter a reason for rejecting.';
    this.errors.set(message ? { [action]: message } : {});
    if (message) afterNextRender(() => (document.getElementById(`${action}-input`) as HTMLElement | null)?.focus(), { injector: this.injector });
    return !message;
  }

  // ---- Actions -------------------------------------------------------------------------------

  assign(): void {
    const c = this.claim()!;
    this.run('assign', this.api.assign(c.id, c.version), 'Claim assigned to you.');
  }

  setReserve(): void {
    if (!this.validate('reserve')) return;
    const c = this.claim()!;
    this.run('reserve', this.api.setReserve(c.id, parseAmount(this.reserve())!, c.version), 'Reserve updated.');
  }

  ask(): void {
    if (!this.validate('ask')) return;
    const c = this.claim()!;
    this.run('ask', this.api.requestInformation(c.id, this.question().trim(), c.version), 'Information request sent to the claimant.');
  }

  private approve(): void {
    const c = this.claim()!;
    this.run('approve', this.api.approve(c.id, parseAmount(this.approveAmount())!, c.version), 'Claim approved.');
  }

  private settle(): void {
    const c = this.claim()!;
    this.run('settle', this.api.settle(c.id, c.version), 'Claim marked as settled.');
  }

  private reject(): void {
    const c = this.claim()!;
    this.run('reject', this.api.reject(c.id, this.reason().trim(), c.version), 'Claim rejected.');
  }

  private run(action: Action, call: Observable<ClaimDetail>, success: string): void {
    if (this.busy() !== null) return; // every officer action goes through here: one request at a time
    this.busy.set(action);
    this.errors.set({});
    call.subscribe({
      next: (claim) => {
        this.busy.set(null);
        this.failure.set(null);
        this.unsentText.set(null);
        this.resetForms(claim);
        this.page.accept(claim);
        this.flash.set(success);
        afterNextRender(() => this.flashBanner()?.focus(), { injector: this.injector });
      },
      error: (err) => {
        this.busy.set(null);
        const problem = toProblem(err);
        if (problem.status === 422) {
          // Bad value: message under the field, from the API's errors map.
          const field = { reserve: 'amount', approve: 'amount', ask: 'question', reject: 'reason' }[action as string] ?? '';
          this.errors.set({ [action]: fieldError(problem, field) ?? problem.detail ?? problem.title });
          this.confirming.set(null);
          // The focused button was disabled or removed: put focus on the field to fix.
          afterNextRender(() => document.getElementById(`${action}-input`)?.focus(), { injector: this.injector });
          return;
        }
        // 409 / 403 / network / 5xx: never retry. Reload even while editing, then explain.
        this.confirming.set(null);
        this.failure.set(problem);
        this.reloaded.set(null);
        this.page.reload().subscribe({
          next: () => {
            this.reloaded.set(true);
            this.clearHiddenForms();
          },
          error: () => this.reloaded.set(false),
        });
        afterNextRender(() => this.failureBanner()?.focus(), { injector: this.injector });
      },
    });
  }

  /**
   * After a reload, forms whose action has gone are cleared. Typed questions or reasons are kept
   * read-only under the banner, so nothing the officer wrote is silently lost.
   */
  private clearHiddenForms(): void {
    const a = this.available();
    const unsent: string[] = [];
    if (!a.ask && this.question().trim()) unsent.push(this.question().trim());
    if (!a.reject && this.reason().trim()) unsent.push(this.reason().trim());
    if (!a.ask) this.question.set('');
    if (!a.reject) this.reason.set('');
    if (!a.approve) this.approveAmount.set('');
    this.unsentText.set(unsent.length ? unsent.join('\n\n') : null);
  }

  private resetForms(claim: ClaimDetail): void {
    this.reserve.set(amountText(claim.reserveAmount));
    this.approveAmount.set('');
    this.question.set('');
    this.reason.set('');
    this.confirming.set(null);
  }

  protected lastGoodTime(): string {
    const d = this.page.updatedAt();
    return d ? formatTime(d) : '';
  }

  protected failureTitle(p: Problem): string {
    if (p.status === 0 || p.status >= 500) return 'Something went wrong. Your action may not have been applied.';
    if (p.status === 403) return 'You are not allowed to do this.';
    return 'Your action was not applied.';
  }
}

function amountText(value: number | null | undefined): string {
  return value === null || value === undefined ? '' : String(value);
}

function parseAmount(text: string): number | null {
  const t = text.trim();
  if (!t || !/^\d+(\.\d{1,2})?$/.test(t)) return null;
  return Number(t);
}
