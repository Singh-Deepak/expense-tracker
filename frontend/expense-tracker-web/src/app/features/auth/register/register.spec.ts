import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting, HttpTestingController } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { Register } from './register';

describe('Register page', () => {
  beforeEach(async () => {
    localStorage.clear();
    await TestBed.configureTestingModule({
      imports: [Register],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
  });

  it('shows validation messages after submitting invalid data', async () => {
    const fixture = TestBed.createComponent(Register);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;

    const set = (id: string, value: string) => {
      const input = el.querySelector<HTMLInputElement>(`#${id}`)!;
      input.value = value;
      input.dispatchEvent(new Event('input'));
    };
    set('fullName', 'w');
    set('email', 'w');
    set('password', 'abc');
    set('confirmPassword', 'abc');

    el.querySelector<HTMLButtonElement>('button[type=submit]')!.click();
    await fixture.whenStable();

    expect(el.querySelectorAll('.invalid-feedback').length).toBeGreaterThan(0);
    expect(el.textContent).toContain('Enter a valid email address.');
  });

  it('shows a mismatch message and sends nothing when passwords differ', async () => {
    const fixture = TestBed.createComponent(Register);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const http = TestBed.inject(HttpTestingController);
    setValues(el, { fullName: 'Jane', email: 'jane@example.com', password: 'Passw0rdOk', confirmPassword: 'Different1' });

    el.querySelector<HTMLButtonElement>('button[type=submit]')!.click();
    await fixture.whenStable();

    expect(el.textContent).toContain('Passwords do not match.');
    http.expectNone(() => true);
  });

  it('sends the registration request when the form is valid', async () => {
    const fixture = TestBed.createComponent(Register);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const http = TestBed.inject(HttpTestingController);
    setValues(el, { fullName: 'Jane', email: 'jane@example.com', password: 'Passw0rdOk', confirmPassword: 'Passw0rdOk' });

    el.querySelector<HTMLButtonElement>('button[type=submit]')!.click();
    await fixture.whenStable();

    const req = http.expectOne((r) => r.url.endsWith('/auth/register'));
    expect(req.request.body).toEqual({ fullName: 'Jane', email: 'jane@example.com', password: 'Passw0rdOk' });
  });
});

function setValues(el: HTMLElement, values: Record<string, string>): void {
  for (const [id, value] of Object.entries(values)) {
    const input = el.querySelector<HTMLInputElement>(`#${id}`)!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
  }
}
