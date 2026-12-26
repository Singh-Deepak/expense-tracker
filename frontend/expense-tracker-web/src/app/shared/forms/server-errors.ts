import { AbstractControl, FormGroup } from '@angular/forms';
import { getErrorMessage, getFieldErrors } from '../../core/models/api-error';

// Copies server-side validation errors onto the matching form controls.
// Returns a general message when none of the errors belong to a field, so the page can show a banner instead.
export function applyServerErrors(form: FormGroup, error: unknown): string | null {
  let attached = false;

  for (const [field, messages] of Object.entries(getFieldErrors(error))) {
    const control: AbstractControl | null = form.get(field);
    if (control) {
      control.setErrors({ server: messages[0] });
      control.markAsTouched();
      attached = true;
    }
  }

  return attached ? null : getErrorMessage(error);
}
