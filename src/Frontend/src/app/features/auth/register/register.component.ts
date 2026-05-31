import { Component, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { ParticleCanvasComponent } from '../../../shared/components/particle-canvas/particle-canvas.component';
import { AuthService } from '../../../core/auth/auth.service';

@Component({
  selector: 'app-register',
  standalone: true,
  imports: [FormsModule, RouterLink, ParticleCanvasComponent],
  templateUrl: './register.component.html',
  styleUrl: '../login/login.component.scss'
})
export class RegisterComponent {
  organizationName = '';
  fullName = '';
  email = '';
  password = '';
  storeName = '';

  loading = signal(false);
  error = signal<string | null>(null);

  constructor(private auth: AuthService, private router: Router) {}

  register() {
    if (!this.organizationName || !this.email || !this.password) {
      this.error.set('Organization, email and password are required.');
      return;
    }
    if (this.password.length < 8) {
      this.error.set('Password must be at least 8 characters.');
      return;
    }
    this.loading.set(true);
    this.error.set(null);
    this.auth.register({
      organizationName: this.organizationName,
      fullName: this.fullName || undefined,
      email: this.email,
      password: this.password,
      storeName: this.storeName || undefined,
      currencyCode: 'USD',
    }).subscribe({
      next: () => { this.loading.set(false); this.router.navigate(['/dashboard']); },
      error: e => { this.loading.set(false); this.error.set(e?.error?.error ?? e?.message ?? 'Registration failed.'); },
    });
  }
}
