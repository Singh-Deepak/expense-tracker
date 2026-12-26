import { provideHttpClient } from '@angular/common/http';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import { AuthService } from '../../core/services/auth.service';
import { Settings } from './settings';

describe('Settings page', () => {
  it('shows the signed-in user and the currency', async () => {
    TestBed.configureTestingModule({
      providers: [
        provideHttpClient(),
        { provide: AuthService, useValue: { user: signal({ id: '1', fullName: 'Jane Doe', email: 'jane@example.com', createdAt: '2026-01-15T00:00:00Z' }), logout: vi.fn() } },
      ],
    });
    const fixture = TestBed.createComponent(Settings);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;

    expect(el.textContent).toContain('Jane Doe');
    expect(el.textContent).toContain('jane@example.com');
    expect(el.textContent).toContain('Jan 15, 2026');
    expect(el.textContent).toContain(environment.currency);
  });
});
