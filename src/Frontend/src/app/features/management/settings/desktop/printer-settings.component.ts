import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';
import { DesktopPrinter, desktopBridge } from '../../../../core/desktop/desktop-bridge';
import { PrinterSettingsService } from '../../../../core/desktop/printer-settings.service';

/**
 * Settings → Printers (desktop edition): which printer prints receipts and return slips, and which
 * prints shelf labels, straight away with no dialog. Kept on this PC. "None" keeps the print dialog.
 */
@Component({
  selector: 'app-printer-settings',
  standalone: true,
  imports: [FormsModule, TranslocoDirective],
  templateUrl: './printer-settings.component.html',
  styleUrl: './desktop-settings.scss',
})
export class PrinterSettingsComponent implements OnInit {
  private printers = inject(PrinterSettingsService);

  /** False when the app is open in a browser instead of the desktop window. */
  readonly inDesktopWindow = !!desktopBridge();
  available = signal<DesktopPrinter[]>([]);
  receipt: string | null = this.printers.choice().receipt;
  label: string | null = this.printers.choice().label;
  saved = signal(false);

  ngOnInit(): void {
    void desktopBridge()?.listPrinters().then(list => this.available.set(list), () => this.available.set([]));
  }

  save(): void {
    this.printers.save({ receipt: this.receipt || null, label: this.label || null });
    this.saved.set(true);
  }
}
