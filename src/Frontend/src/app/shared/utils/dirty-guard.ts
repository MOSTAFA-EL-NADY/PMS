import { Component, input, signal } from '@angular/core';
import { TranslocoDirective } from '@jsverse/transloco';

/**
 * Keeps a long form dialog open when an outside click or Escape would throw away what was typed.
 * The form's values are snapshotted when it opens (or once its data has loaded); a dismiss while
 * they differ is refused and `hint` turns on, which `<app-unsaved-hint>` shows in the footer.
 * Cancel / ✕ don't go through the guard — they still close and discard.
 *
 *   readonly guard = new DirtyGuard(() => ({ name: this.name, notes: this.notes }));
 *   open():    …fill the fields…; this.guard.mark();
 *   dismiss(): void { this.guard.dismiss(() => this.close()); }
 *   template:  (click)="$event.target===$event.currentTarget ? dismiss() : null"
 *              appDialog (dialogClose)="dismiss()"
 *              <app-unsaved-hint [show]="guard.hint()" />   (first child of .modal-footer)
 */
export class DirtyGuard {
  /** True after a dismiss was refused; cleared by `mark()`. */
  readonly hint = signal(false);
  private initial: string | null = null;

  /** `snapshot` returns the form's current values (anything JSON-serialisable). */
  constructor(private readonly snapshot: () => unknown) {}

  /** Remembers the current values as the unchanged state (call when the dialog opens or its data loads). */
  mark(): void {
    this.initial = JSON.stringify(this.snapshot());
    this.hint.set(false);
  }

  /** Whether the values differ from the last `mark()` (never dirty before the first one). */
  isDirty(): boolean {
    return this.initial !== null && JSON.stringify(this.snapshot()) !== this.initial;
  }

  /** For a backdrop click or Escape: runs `close` when nothing changed, otherwise shows the hint and keeps the dialog open. */
  dismiss(close: () => void): void {
    if (this.isDirty()) { this.hint.set(true); return; }
    this.hint.set(false);
    close();
  }
}

/** The "you have unsaved changes" line a refused dismiss shows; put it first in `.modal-footer`. */
@Component({
  selector: 'app-unsaved-hint',
  standalone: true,
  imports: [TranslocoDirective],
  template: `<ng-container *transloco="let tr">@if (show()) { <span class="unsaved-hint">{{ tr('common.unsavedHint') }}</span> }</ng-container>`,
  host: { role: 'status', 'aria-live': 'polite' },
  styles: [`
    :host { margin-inline-end: auto; align-self: center; min-width: 0; }
    .unsaved-hint { display: block; color: var(--color-warning); font-size: 13px; animation: unsavedHintIn 0.2s ease-out; }
    @keyframes unsavedHintIn { from { opacity: 0; transform: translateY(4px); } to { opacity: 1; transform: none; } }
  `],
})
export class UnsavedHintComponent {
  readonly show = input(false);
}
