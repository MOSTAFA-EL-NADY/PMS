import { Component, Input } from '@angular/core';

@Component({
  selector: 'app-topbar',
  standalone: true,
  imports: [],
  templateUrl: './topbar.component.html',
  styleUrl: './topbar.component.scss'
})
export class TopbarComponent {
  @Input() storeName    = 'Downtown Store';
  @Input() userName     = 'John Doe';
  @Input() userInitials = 'JD';
}
