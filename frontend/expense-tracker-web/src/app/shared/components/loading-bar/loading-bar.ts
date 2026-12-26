import { Component, inject } from '@angular/core';
import { LoadingService } from '../../../core/services/loading.service';

// A thin animated bar at the very top of the page while any request is running.
@Component({
  selector: 'app-loading-bar',
  styles: `
    .bar { position: fixed; top: 0; left: 0; right: 0; height: 3px; z-index: 2200; overflow: hidden; background: rgba(79, 70, 229, 0.15); }
    .bar::after { content: ''; position: absolute; inset: 0; width: 40%; background: #4f46e5; animation: slide 1.1s ease-in-out infinite; }
    .notice { position: fixed; top: 12px; left: 50%; transform: translateX(-50%); z-index: 2200; max-width: 92vw; }
    @keyframes slide { from { transform: translateX(-100%); } to { transform: translateX(250%); } }
    @media (prefers-reduced-motion: reduce) { .bar::after { animation: none; width: 100%; } }
  `,
  template: `
    @if (loading.isLoading()) {
      <div class="bar" role="progressbar" aria-label="Loading"></div>
    }
    @if (loading.isSlow()) {
      <div class="notice alert alert-info shadow-sm py-2 px-3 mb-0 small" role="status">
        Waking up the server. The first request after a quiet period can take up to a minute.
      </div>
    }
  `,
})
export class LoadingBar {
  protected readonly loading = inject(LoadingService);
}
