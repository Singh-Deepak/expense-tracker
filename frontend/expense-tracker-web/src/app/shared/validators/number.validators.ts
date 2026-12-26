import { AbstractControl, ValidationErrors, ValidatorFn } from '@angular/forms';

// Rejects numbers with more decimal places than a currency allows (the backend enforces 2 as well).
export function maxDecimals(places: number): ValidatorFn {
  return (control: AbstractControl): ValidationErrors | null => {
    const value = control.value;
    if (value === null || value === undefined || value === '') {
      return null;
    }
    const decimals = (String(value).split('.')[1] ?? '').length;
    return decimals > places ? { maxDecimals: { places } } : null;
  };
}
