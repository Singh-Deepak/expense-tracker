import { Component, input } from '@angular/core';

// A simple bar-chart mark: no image files needed, and it scales cleanly at any size.
@Component({
  selector: 'app-logo',
  template: `
    <span class="d-inline-flex align-items-center gap-2">
      <svg [attr.width]="size()" [attr.height]="size()" viewBox="0 0 32 32" aria-hidden="true" focusable="false">
        <rect width="32" height="32" rx="8" fill="#4f46e5" />
        <rect x="8" y="16" width="4" height="8" rx="1" fill="#fff" />
        <rect x="14" y="11" width="4" height="13" rx="1" fill="#fff" />
        <rect x="20" y="7" width="4" height="17" rx="1" fill="#fff" />
      </svg>
      @if (showText()) {
        <span class="fw-semibold fs-5 text-nowrap">Expense Tracker</span>
      }
    </span>
  `,
})
export class AppLogo {
  readonly size = input(32);
  readonly showText = input(true);
}
