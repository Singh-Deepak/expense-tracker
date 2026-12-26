import { Component, input } from '@angular/core';

@Component({
  selector: 'app-stat-card',
  template: `
    <div class="card border-0 shadow-sm h-100">
      <div class="card-body">
        <div class="text-muted small">{{ label() }}</div>
        <div class="fs-4 fw-semibold text-truncate" [title]="value()">{{ value() }}</div>
        @if (hint(); as text) {
          <div class="text-muted small text-truncate" [title]="text">{{ text }}</div>
        }
      </div>
    </div>
  `,
})
export class StatCard {
  readonly label = input.required<string>();
  readonly value = input.required<string>();
  readonly hint = input<string>();
}
