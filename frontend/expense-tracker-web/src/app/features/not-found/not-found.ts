import { Component } from '@angular/core';
import { RouterLink } from '@angular/router';

@Component({
  selector: 'app-not-found',
  imports: [RouterLink],
  template: `
    <div class="text-center py-5">
      <div class="display-1 fw-bold text-primary">404</div>
      <h1 class="h3">Page not found</h1>
      <p class="text-muted">The page you are looking for does not exist or has moved.</p>
      <a routerLink="/dashboard" class="btn btn-primary">Back to the dashboard</a>
    </div>
  `,
})
export class NotFound {}
