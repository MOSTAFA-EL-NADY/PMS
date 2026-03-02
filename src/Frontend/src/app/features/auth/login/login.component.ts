import { Component } from '@angular/core';
import { Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { ParticleCanvasComponent } from '../../../shared/components/particle-canvas/particle-canvas.component';

@Component({
  selector: 'app-login',
  standalone: true,
  imports: [FormsModule, ParticleCanvasComponent],
  templateUrl: './login.component.html',
  styleUrl: './login.component.scss'
})
export class LoginComponent {
  email    = '';
  password = '';
  remember = false;
  showPassword = false;

  constructor(private router: Router) {}

  login() {
    this.router.navigate(['/dashboard']);
  }
}
