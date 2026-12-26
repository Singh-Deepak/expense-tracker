import { ComponentRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { AbstractControl, FormControl } from '@angular/forms';
import { FieldError } from './field-error';

describe('FieldError', () => {
  async function render(control: AbstractControl) {
    const fixture = TestBed.createComponent(FieldError);
    (fixture.componentRef as ComponentRef<FieldError>).setInput('control', control);
    await fixture.whenStable();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  }

  it('shows nothing until the user has touched the field', async () => {
    const control = new FormControl('', { validators: [() => ({ required: true })] });
    control.updateValueAndValidity();
    const { el } = await render(control);

    expect(el.textContent?.trim()).toBe('');
  });

  it.each<[string, Record<string, unknown>, string]>([
    ['required', { required: true }, 'This field is required.'],
    ['email', { email: true }, 'Enter a valid email address.'],
    ['minlength', { minlength: { requiredLength: 8, actualLength: 3 } }, 'Use at least 8 characters.'],
    ['maxlength', { maxlength: { requiredLength: 100, actualLength: 120 } }, 'Use at most 100 characters.'],
    ['min (amount)', { min: { min: 0.01, actual: 0 } }, 'Amount must be greater than 0.'],
    ['min (other)', { min: { min: 5, actual: 1 } }, 'Must be at least 5.'],
    ['max', { max: { max: 10, actual: 99 } }, 'This number is too large.'],
    ['maxDecimals', { maxDecimals: { places: 2 } }, 'Use at most 2 decimal places.'],
    ['uppercase', { uppercase: true }, 'Include an uppercase letter.'],
    ['lowercase', { lowercase: true }, 'Include a lowercase letter.'],
    ['digit', { digit: true }, 'Include a digit.'],
    ['notBlank', { notBlank: true }, 'Enter a name.'],
    ['duplicate', { duplicate: true }, 'You already have a category with this name.'],
    ['server', { server: 'The server said no.' }, 'The server said no.'],
    ['an unknown error', { somethingNew: true }, 'This value is invalid.'],
  ])('explains %s once the field is touched', async (_label, errors, message) => {
    const control = new FormControl('x');
    control.setErrors(errors);
    control.markAsTouched();
    const { el } = await render(control);

    expect(el.textContent).toContain(message);
  });

  it('updates as the user fixes the problem', async () => {
    const control = new FormControl('', { validators: [(c) => (c.value ? null : { required: true })] });
    control.markAsTouched();
    const { fixture, el } = await render(control);
    expect(el.textContent).toContain('This field is required.');

    control.setValue('now valid');
    await fixture.whenStable();

    expect(el.textContent?.trim()).toBe('');
  });
});
