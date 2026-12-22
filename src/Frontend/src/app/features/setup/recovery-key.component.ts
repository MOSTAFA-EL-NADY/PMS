import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { Router } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { AuthService } from '../../core/auth/auth.service';
import { DesktopApi } from '../../core/desktop/desktop.api';
import { ErrorMessageService } from '../../core/i18n/error-message.service';
import { LanguageSwitcherComponent } from '../../shared/components/language-switcher/language-switcher.component';
import { ParticleCanvasComponent } from '../../shared/components/particle-canvas/particle-canvas.component';
import { printRecoveryKey } from './print-recovery-key';

/**
 * Desktop edition, right after setup: the recovery key, to print or write down. It opens this
 * shop's backups on another PC and lets the owner set a new password; nobody can make another.
 */
@Component({
  selector: 'app-recovery-key',
  standalone: true,
  imports: [FormsModule, TranslocoDirective, ParticleCanvasComponent, LanguageSwitcherComponent],
  templateUrl: './recovery-key.component.html',
  styleUrls: ['../auth/login/login.component.scss', './setup.component.scss'],
})
export class RecoveryKeyComponent implements OnInit {
  private api = inject(DesktopApi);
  private auth = inject(AuthService);
  private errors = inject(ErrorMessageService);
  private router = inject(Router);

  key = signal<string | null>(null);
  error = signal<string | null>(null);
  kept = false;
  copied = signal(false);

  ngOnInit(): void {
    this.api.recoveryKey().subscribe({
      next: key => this.key.set(key),
      error: e => this.error.set(this.errors.message(e)),
    });
  }

  copy(): void {
    const key = this.key();
    if (key) void navigator.clipboard?.writeText(key).then(() => this.copied.set(true), () => undefined);
  }

  print(): void {
    const key = this.key();
    if (key) printRecoveryKey(key, this.auth.user()?.tenantName ?? '');
  }

  continue(): void {
    this.router.navigateByUrl(this.auth.landingRoute());
  }
}
