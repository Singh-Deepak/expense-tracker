import { DatePipe } from '@angular/common';
import { Component, inject, signal } from '@angular/core';
import { environment } from '../../../environments/environment';
import { getErrorMessage } from '../../core/models/api-error';
import { AuthService } from '../../core/services/auth.service';
import { ToastService } from '../../core/services/toast.service';
import { ConfirmDialog } from '../../shared/components/confirm-dialog/confirm-dialog';
import { ExportMenu } from '../../shared/components/export-menu/export-menu';
import { Icon } from '../../shared/components/icon/icon';

@Component({
  selector: 'app-settings',
  imports: [DatePipe, Icon, ExportMenu, ConfirmDialog],
  templateUrl: './settings.html',
})
export class Settings {
  protected readonly auth = inject(AuthService);
  private readonly toasts = inject(ToastService);
  protected readonly currency = environment.currency;

  protected readonly confirmingDelete = signal(false);
  protected readonly deleting = signal(false);

  protected logout(): void {
    this.auth.logout();
  }

  protected deleteAccount(): void {
    this.deleting.set(true);
    this.auth.deleteAccount().subscribe({
      // On success the service signs out and goes to the login page, so there is nothing more to do here.
      error: (error: unknown) => {
        this.deleting.set(false);
        this.confirmingDelete.set(false);
        this.toasts.error(getErrorMessage(error));
      },
    });
  }
}
