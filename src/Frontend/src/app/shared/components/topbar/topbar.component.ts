import { Component, computed, inject } from '@angular/core';
import { Router } from '@angular/router';
import { TranslocoDirective } from '@jsverse/transloco';
import { AuthService } from '../../../core/auth/auth.service';
import { LanguageSwitcherComponent } from '../language-switcher/language-switcher.component';

@Component({
  selector: 'app-topbar',
  standalone: true,
  imports: [LanguageSwitcherComponent, TranslocoDirective],
  templateUrl: './topbar.component.html',
  styleUrl: './topbar.component.scss'
})
export class TopbarComponent {
  private auth = inject(AuthService);
  private router = inject(Router);

  readonly user = this.auth.user;
  readonly userName = computed(() => this.user()?.username ?? 'User');
  readonly tenantName = computed(() => this.user()?.tenantName ?? 'Store');
  readonly initials = computed(() => {
    const name = this.user()?.username ?? 'U';
    return name.split(' ').filter(Boolean).map(p => p[0]).join('').slice(0, 2).toUpperCase() || 'U';
  });

  logout() {
    this.auth.logout();
    this.router.navigate(['/login']);
  }
}
