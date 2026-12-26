import { FormControl, FormGroup } from '@angular/forms';
import { matchFields, passwordStrength } from './password.validators';

describe('password validators', () => {
  it('accepts a strong password', () => {
    expect(passwordStrength(new FormControl('Passw0rdOk'))).toBeNull();
  });

  it('reports each missing character class', () => {
    expect(passwordStrength(new FormControl('alllowercase'))).toEqual({ uppercase: true, digit: true });
    expect(passwordStrength(new FormControl('ALLUPPER1'))).toEqual({ lowercase: true });
  });

  it('leaves empty values to the required validator', () => {
    expect(passwordStrength(new FormControl(''))).toBeNull();
  });

  it('matchFields flags different values', () => {
    const group = new FormGroup({ a: new FormControl('x'), b: new FormControl('y') });

    expect(matchFields('a', 'b')(group)).toEqual({ fieldsMismatch: true });
    group.controls.b.setValue('x');
    expect(matchFields('a', 'b')(group)).toBeNull();
  });
});
