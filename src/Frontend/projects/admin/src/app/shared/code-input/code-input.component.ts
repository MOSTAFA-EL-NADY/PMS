import { Component, ElementRef, computed, input, model, output, viewChild } from '@angular/core';

/** Digits in a code from an authenticator app (AdminAccountRules.TotpCodeLength on the server). */
export const CODE_LENGTH = 6;

/**
 * The six-digit code as one real input (typing, pasting, the phone's one-time-code autofill and
 * screen readers all work on it) drawn as six cells. Digits always run left to right, in Arabic too,
 * because the app shows them that way. Emits `complete` when the sixth digit arrives.
 */
@Component({
  selector: 'admin-code-input',
  template: `
    <div class="code" dir="ltr" [class.code--error]="invalid()" (click)="focus()">
      <input #field class="code-field" [id]="inputId()" [attr.aria-describedby]="describedBy() || null"
             [attr.aria-invalid]="invalid()" inputmode="numeric" autocomplete="one-time-code" [attr.maxlength]="length"
             [value]="value()" (input)="onInput(field.value)" [disabled]="disabled()" spellcheck="false">
      @for (cell of cells(); track $index) {
        <span class="cell" [class.cell--filled]="cell !== ''" [class.cell--next]="$index === value().length"
              aria-hidden="true">{{ cell }}</span>
      }
    </div>`,
  styleUrl: './code-input.component.scss',
})
export class CodeInputComponent {
  readonly length = CODE_LENGTH;
  readonly value = model('');
  readonly inputId = input.required<string>();
  readonly describedBy = input<string>('');
  readonly invalid = input(false);
  readonly disabled = input(false);
  readonly complete = output<string>();

  private field = viewChild.required<ElementRef<HTMLInputElement>>('field');

  readonly cells = computed(() => Array.from({ length: CODE_LENGTH }, (_, i) => this.value()[i] ?? ''));

  onInput(raw: string): void {
    // Keep digits only (a pasted "123 456" or "123-456" works), at most six.
    const digits = (raw ?? '').replace(/\D/g, '').slice(0, CODE_LENGTH);
    this.value.set(digits);
    this.field().nativeElement.value = digits;
    if (digits.length === CODE_LENGTH) this.complete.emit(digits);
  }

  focus(): void {
    this.field().nativeElement.focus();
  }

  /** Empties the cells for a new try; focus comes back once the field is enabled again. */
  clear(): void {
    this.value.set('');
    setTimeout(() => this.focus());
  }
}
