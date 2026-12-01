import { afterNextRender, Component, computed, ElementRef, inject, Injector, OnInit, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ApiService } from '../core/api.service';
import { Policy, Problem } from '../core/api.models';
import { localToday } from '../core/format';
import { fieldError, toProblem } from '../core/problem';
import { DatePipe, MoneyPipe } from '../shared/pipes';

const MAX_TEXT = 2000;

/** Mirrors the API rules: date not in the future, loss above 0 with at most 2 decimals (it may exceed the sum insured). */
function notInFuture(control: AbstractControl): ValidationErrors | null {
  return control.value && control.value > localToday() ? { future: true } : null;
}
function positive(control: AbstractControl): ValidationErrors | null {
  const text = String(control.value ?? '').trim();
  // Digits with at most 2 decimals, like the API (no thousands separators).
  return !/^\d+(\.\d{1,2})?$/.test(text) || !(Number(text) > 0) ? { positive: true } : null;
}

/** Report an incident. All five fields required; 422 messages from the API land under their field. */
@Component({
  selector: 'ct-report',
  imports: [ReactiveFormsModule, RouterLink, MoneyPipe, DatePipe],
  templateUrl: './report.html',
  styleUrl: './claimant.css',
})
export class Report implements OnInit {
  private api = inject(ApiService);
  /** For focus moves that must wait until the change is on screen. */
  private injector = inject(Injector);
  private router = inject(Router);
  private host = inject(ElementRef<HTMLElement>);

  protected readonly maxText = MAX_TEXT;
  protected readonly today = localToday();
  protected readonly policies = signal<Policy[]>([]);
  protected readonly policiesLoading = signal(true);
  protected readonly loadError = signal<Problem | null>(null);
  protected readonly submitting = signal(false);
  protected readonly serverError = signal<Problem | null>(null);
  protected readonly submitted = signal(false);

  protected readonly form = inject(FormBuilder).nonNullable.group({
    policyId: ['', Validators.required],
    incidentDate: ['', [Validators.required, notInFuture]],
    incidentLocation: ['', [Validators.required, Validators.maxLength(MAX_TEXT)]],
    description: ['', [Validators.required, Validators.maxLength(MAX_TEXT)]],
    estimatedLoss: ['', [positive]],
  });

  private readonly policyId = toSignal(this.form.controls.policyId.valueChanges, { initialValue: '' });
  private readonly descriptionValue = toSignal(this.form.controls.description.valueChanges, { initialValue: '' });
  protected readonly policy = computed(() => this.policies().find((p) => p.id === this.policyId()) ?? null);
  protected readonly descriptionCount = computed(() => this.descriptionValue().length.toLocaleString('en'));

  ngOnInit(): void {
    this.loadPolicies();
  }

  loadPolicies(): void {
    this.policiesLoading.set(true);
    this.loadError.set(null);
    this.form.controls.policyId.disable();
    this.api.policies().subscribe({
      next: (p) => {
        this.policies.set(p);
        this.policiesLoading.set(false);
        this.form.controls.policyId.enable();
      },
      error: (err) => {
        this.loadError.set(toProblem(err));
        this.policiesLoading.set(false);
      },
    });
  }

  /** Client message first (after blur or submit), then the API's 422 message for that field. */
  protected error(field: keyof typeof this.form.controls): string | null {
    const control = this.form.controls[field];
    if (control.invalid && (control.touched || this.submitted())) {
      const e = control.errors ?? {};
      if (e['future']) return 'Choose a date that is today or earlier.';
      if (e['positive']) return 'Enter an amount greater than 0, with at most 2 decimals.';
      if (e['maxlength']) return `Use at most ${MAX_TEXT} characters.`;
      return messages[field];
    }
    return fieldError(this.serverError(), field);
  }

  /** 422 messages that don't belong to a form field go in one banner. */
  protected readonly unmappedErrors = computed(() => {
    const errors = this.serverError()?.errors ?? {};
    const fields = Object.keys(this.form.controls).map((k) => k.toLowerCase());
    return Object.entries(errors)
      .filter(([key]) => !fields.includes(key.toLowerCase()))
      .flatMap(([, list]) => list);
  });

  submit(): void {
    // Enter pressed twice or a double click: the disabled button alone doesn't stop a second form submit.
    if (this.submitting()) return;
    this.submitted.set(true);
    this.serverError.set(null);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      // After the next render, so aria-invalid is on the fields.
      afterNextRender(() => this.focusFirstInvalid(), { injector: this.injector });
      return;
    }
    const v = this.form.getRawValue();
    this.submitting.set(true);
    this.api
      .submitClaim({
        policyId: v.policyId,
        incidentDate: v.incidentDate,
        incidentLocation: v.incidentLocation.trim(),
        description: v.description.trim(),
        estimatedLoss: Number(v.estimatedLoss),
      })
      .subscribe({
        next: (res) =>
          this.router.navigate(['/my/claims', res.id], { state: { flash: `Claim ${res.claimNumber} submitted.` } }),
        error: (err) => {
          // Keep everything the claimant typed; show the reasons.
          this.submitting.set(false);
          this.serverError.set(toProblem(err));
          afterNextRender(() => this.focusFirstInvalid(), { injector: this.injector });
        },
      });
  }

  private focusFirstInvalid(): void {
    const el = this.host.nativeElement.querySelector('[aria-invalid="true"], .banner-error') as HTMLElement | null;
    el?.focus();
  }
}

const messages: Record<string, string> = {
  policyId: 'Choose a policy.',
  incidentDate: 'Enter the incident date.',
  incidentLocation: 'Enter where it happened.',
  description: 'Describe what happened.',
  estimatedLoss: 'Enter an amount greater than 0.',
};
