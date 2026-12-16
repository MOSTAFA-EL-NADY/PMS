import { Component, signal, inject } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { FormsModule } from '@angular/forms';
import { LanguageSwitcherComponent } from '../../../shared/components/language-switcher/language-switcher.component';
import { ParticleCanvasComponent } from '../../../shared/components/particle-canvas/particle-canvas.component';
import { AuthService } from '../../../core/auth/auth.service';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [FormsModule, RouterLink, ParticleCanvasComponent, LanguageSwitcherComponent, TranslocoDirective],
  templateUrl: './login.component.html',
  styleUrl: './login.component.scss'
})
export class LoginComponent {
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);

  email = '';
  password = '';
  showPassword = false;
  readonly year = new Date().getFullYear();

  loading = signal(false);
  error = signal<string | null>(null);

  constructor(private auth: AuthService, private router: Router) {}

  login() {
    if (!this.email || !this.password) {
      this.error.set(this.transloco.translate('auth.login.missingFields'));
      return;
    }
    this.loading.set(true);
    this.error.set(null);
    this.auth.login({ email: this.email, password: this.password }).subscribe({
      next: () => { this.loading.set(false); this.router.navigate(['/dashboard']); },
      error: e => { this.loading.set(false); this.error.set(this.errors.message(e)); },
    });
  }
}
