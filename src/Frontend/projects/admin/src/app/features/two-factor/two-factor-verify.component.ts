import { Component, inject, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { ErrorMessageService } from '@pms/core/i18n/error-message.service';
import { AdminAuthService } from '../../core/admin-auth.service';
import { AuthFrameComponent } from '../../shared/auth-frame/auth-frame.component';
import { CODE_LENGTH, CodeInputComponent } from '../../shared/code-input/code-input.component';

/** Step 2 of every later sign-in: the code from the authenticator app. */
@Component({
  selector: 'admin-two-factor-verify',
  imports: [TranslocoDirective, AuthFrameComponent, CodeInputComponent],
  templateUrl: './two-factor-verify.component.html',
  styleUrl: './two-factor.component.scss',
})
export class TwoFactorVerifyComponent {
  private auth = inject(AdminAuthService);
  private router = inject(Router);
  private errors = inject(ErrorMessageService);
  private codeInput = viewChild(CodeInputComponent);

  readonly error = signal<string | null>(null);
  readonly checking = signal(false);
  readonly code = signal('');

  verify(): void {
    if (this.code().length !== CODE_LENGTH || this.checking()) return;
    this.checking.set(true);
    this.error.set(null);
    this.auth.verifyTotp(this.code()).subscribe({
      next: () => void this.router.navigate(['/home']),
      error: e => {
        this.error.set(this.errors.message(e));
        this.checking.set(false);
        this.codeInput()?.clear();
      },
    });
  }

  startOver(): void {
    this.auth.cancelStep();
    void this.router.navigate(['/sign-in']);
  }
}
