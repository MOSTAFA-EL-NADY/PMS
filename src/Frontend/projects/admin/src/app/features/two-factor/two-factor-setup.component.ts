import { Component, OnInit, inject, signal, viewChild } from '@angular/core';
import { Router } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { ErrorMessageService } from '@pms/core/i18n/error-message.service';
import { AdminAuthService } from '../../core/admin-auth.service';
import { TotpSetup } from '../../core/models';
import { AuthFrameComponent } from '../../shared/auth-frame/auth-frame.component';
import { CODE_LENGTH, CodeInputComponent } from '../../shared/code-input/code-input.component';

/** First sign-in: scan the QR code (or type the key), then confirm with the code the app shows. */
@Component({
  selector: 'admin-two-factor-setup',
  imports: [TranslocoDirective, AuthFrameComponent, CodeInputComponent],
  templateUrl: './two-factor-setup.component.html',
  styleUrl: './two-factor.component.scss',
})
export class TwoFactorSetupComponent implements OnInit {
  private auth = inject(AdminAuthService);
  private router = inject(Router);
  private errors = inject(ErrorMessageService);
  private codeInput = viewChild(CodeInputComponent);

  readonly setup = signal<TotpSetup | null>(null);
  readonly loadError = signal<string | null>(null);
  readonly error = signal<string | null>(null);
  readonly confirming = signal(false);
  readonly code = signal('');

  ngOnInit(): void {
    this.load();
  }

  load(): void {
    this.loadError.set(null);
    this.auth.startTotpSetup().subscribe({
      next: setup => this.setup.set(setup),
      error: e => this.loadError.set(this.errors.message(e)),
    });
  }

  confirm(): void {
    if (this.code().length !== CODE_LENGTH || this.confirming()) return;
    this.confirming.set(true);
    this.error.set(null);
    this.auth.confirmTotpSetup(this.code()).subscribe({
      next: () => void this.router.navigate(['/home']),
      error: e => {
        this.error.set(this.errors.message(e));
        this.confirming.set(false);
        this.codeInput()?.clear();
      },
    });
  }

  startOver(): void {
    this.auth.cancelStep();
    void this.router.navigate(['/sign-in']);
  }
}
