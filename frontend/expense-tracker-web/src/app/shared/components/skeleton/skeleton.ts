import { Component, input } from '@angular/core';

// Grey placeholders shown during the first load, shaped like the content they stand in for so the page does not jump.
// The 'table' variant has no card of its own: it is meant to sit inside an existing card.
@Component({
  selector: 'app-skeleton',
  template: `
    <div role="status" aria-label="Loading">
      @switch (variant()) {
        @case ('cards') {
          <div class="row g-3 mb-3 placeholder-glow">
            @for (n of [1, 2, 3, 4]; track n) {
              <div class="col-6 col-lg-3">
                <div class="card border-0 shadow-sm"><div class="card-body">
                  <span class="placeholder col-5 mb-2"></span><span class="placeholder col-8 placeholder-lg"></span>
                </div></div>
              </div>
            }
          </div>
          <div class="row g-3 placeholder-glow">
            <div class="col-12 col-lg-5"><div class="card border-0 shadow-sm"><div class="card-body"><span class="placeholder col-12" style="height: 260px"></span></div></div></div>
            <div class="col-12 col-lg-7"><div class="card border-0 shadow-sm"><div class="card-body"><span class="placeholder col-12" style="height: 260px"></span></div></div></div>
          </div>
        }
        @case ('table') {
          <div class="card-body placeholder-glow">
            @for (n of [1, 2, 3, 4, 5, 6]; track n) {
              <div class="d-flex gap-3 py-2"><span class="placeholder col-2"></span><span class="placeholder col-5"></span><span class="placeholder col-2 ms-auto"></span></div>
            }
          </div>
        }
        @default {
          <div class="card border-0 shadow-sm"><div class="card-body placeholder-glow">
            <span class="placeholder col-4 mb-2"></span><span class="placeholder col-7"></span>
          </div></div>
        }
      }
      <span class="visually-hidden">Loading...</span>
    </div>
  `,
})
export class Skeleton {
  readonly variant = input<'cards' | 'table' | 'card'>('card');
}
