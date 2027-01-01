import { Component, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { ErrorMessageService } from '@pms/core/i18n/error-message.service';
import { AdminAuthService } from '../../core/admin-auth.service';
import { AuthFrameComponent } from '../../shared/auth-frame/auth-frame.component';

/** Step 1: email and password. The answer says whether two-factor is set up already. */
@Component({
  selector: 'admin-sign-in',
  imports: [FormsModule, TranslocoDirective, AuthFrameComponent],
  templateUrl: './sign-in.component.html',
})
export class SignInComponent {
  private auth = inject(AdminAuthService);
  private router = inject(Router);
  private errors = inject(ErrorMessageService);

  /** Why the last session ended (AUTH.SESSION_CHANGED…), from the interceptor. */
  readonly reason = inject(ActivatedRoute).snapshot.queryParamMap.get('reason');

  email = '';
  password = '';
  showPassword = false;
  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  /** Submitted with an empty field (checked here; the form is novalidate). */
  readonly missingFields = signal(false);

  submit(): void {
    if (!this.email.trim() || !this.password) {
      this.missingFields.set(true);
      return;
    }
    this.missingFields.set(false);
    this.loading.set(true);
    this.error.set(null);
    this.auth.login(this.email.trim(), this.password).subscribe({
      next: step => void this.router.navigate([step.next === 'totpSetup' ? '/two-factor/setup' : '/two-factor']),
      error: e => { this.error.set(this.errors.message(e)); this.loading.set(false); },
    });
  }
}
