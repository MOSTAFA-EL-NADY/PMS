import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { ErrorMessageService } from '@pms/core/i18n/error-message.service';
import { AdminAuthService } from '../../core/admin-auth.service';

/** Password lengths (PMS.Domain/Common/PasswordRules): change both together. */
const MIN_PASSWORD = 8;
const MAX_PASSWORD = 128;

/** My account: a new password. Other sessions end; this one carries on with a new token. */
@Component({
  selector: 'admin-account',
  imports: [FormsModule, TranslocoDirective],
  templateUrl: './account.component.html',
})
export class AccountComponent {
  private auth = inject(AdminAuthService);
  private errors = inject(ErrorMessageService);

  readonly admin = this.auth.admin;
  readonly minPassword = MIN_PASSWORD;
  readonly maxPassword = MAX_PASSWORD;

  current = '';
  next = '';
  repeat = '';
  readonly saving = signal(false);
  readonly error = signal<string | null>(null);
  /** A check the screen makes itself (translation key). */
  readonly problem = signal<string | null>(null);
  readonly saved = signal(false);

  save(): void {
    this.saved.set(false);
    this.error.set(null);
    if (!this.current || !this.next) return this.problem.set('account.missing');
    if (this.next.length < MIN_PASSWORD) return this.problem.set('account.tooShort');
    if (this.next !== this.repeat) return this.problem.set('account.noMatch');
    this.problem.set(null);
    this.saving.set(true);
    this.auth.changePassword(this.current, this.next).subscribe({
      next: () => {
        this.saving.set(false);
        this.saved.set(true);
        this.current = this.next = this.repeat = '';
      },
      error: e => { this.error.set(this.errors.message(e)); this.saving.set(false); },
    });
  }
}
