import { Component, computed, input } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { AbstractControl } from '@angular/forms';
import { startWith, switchMap } from 'rxjs';

const MESSAGES: Record<string, (error: unknown) => string> = {
  required: () => 'This field is required.',
  email: () => 'Enter a valid email address.',
  minlength: (e) => `Use at least ${(e as { requiredLength: number }).requiredLength} characters.`,
  maxlength: (e) => `Use at most ${(e as { requiredLength: number }).requiredLength} characters.`,
  min: (e) => (e as { min: number }).min <= 0.01 ? 'Amount must be greater than 0.' : `Must be at least ${(e as { min: number }).min}.`,
  max: () => 'This number is too large.',
  maxDecimals: (e) => `Use at most ${(e as { places: number }).places} decimal places.`,
  uppercase: () => 'Include an uppercase letter.',
  lowercase: () => 'Include a lowercase letter.',
  digit: () => 'Include a digit.',
  notBlank: () => 'Enter a name.',
  duplicate: () => 'You already have a category with this name.',
  server: (e) => e as string,
};

// Shows the first validation message of a control once the user has touched it.
@Component({
  selector: 'app-field-error',
  template: `
    @if (message(); as text) {
      <div class="invalid-feedback d-block">{{ text }}</div>
    }
  `,
})
export class FieldError {
  readonly control = input.required<AbstractControl>();

  // Components are OnPush by default, so control state (touched, errors) must reach the template through a signal.
  private readonly controlEvents = toSignal(
    toObservable(this.control).pipe(switchMap((control) => control.events.pipe(startWith(null)))),
  );

  protected readonly message = computed(() => {
    this.controlEvents();
    const control = this.control();
    if (!control.errors || !(control.touched || control.dirty)) {
      return null;
    }
    const [key, value] = Object.entries(control.errors)[0];
    return MESSAGES[key]?.(value) ?? 'This value is invalid.';
  });
}
