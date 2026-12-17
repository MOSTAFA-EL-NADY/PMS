import { ChangeDetectionStrategy, Component, ElementRef, booleanAttribute, computed, forwardRef, input, signal, viewChild } from '@angular/core';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';
import { TranslocoDirective } from '@jsverse/transloco';

/**
 * A whole-number field with − and + around it — the one quantity control used across the app
 * (returns, inventory, purchasing, promotions, loyalty points). Works with [(ngModel)] like an input.
 *
 * - − sits at the inline start and + at the inline end, so both follow the page direction.
 * - The buttons stop at `min`/`max` and are disabled there. A typed value outside them is kept as
 *   typed and marked invalid (aria-invalid), so the form or the server still reports it — a stock
 *   transfer of 1000 must not quietly become 40. With `clamp` it is pulled back to the nearest bound
 *   instead, when the field is left. An empty field stays empty (null) so a form can say "required".
 * - The field keeps the arrow keys (it is a spinbutton to a screen reader); the buttons are skipped
 *   by Tab so moving through a form stays one stop per field, and point at it with aria-controls.
 * - The browser's own spinner is hidden by `.stepper-input` in styles.scss.
 *
 *   <app-number-stepper inputId="adjust-quantity" [min]="1" [(ngModel)]="adjustQuantity" />
 */
@Component({
  selector: 'app-number-stepper',
  standalone: true,
  imports: [TranslocoDirective],
  changeDetection: ChangeDetectionStrategy.OnPush,
  providers: [{ provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => NumberStepperComponent), multi: true }],
  host: { class: 'stepper', '[class.stepper-compact]': 'compact()', '[class.is-disabled]': 'isDisabled()', '[class.is-invalid]': 'outOfRange()' },
  template: `
    <ng-container *transloco="let t">
      <button type="button" class="stepper-btn" tabindex="-1" data-step="down"
              [disabled]="isDisabled() || atMin()" (click)="nudge(-1)"
              [attr.aria-label]="t('common.stepper.decrease')" [attr.aria-controls]="inputId() || null">
        <svg viewBox="0 0 16 16" aria-hidden="true"><path d="M3.5 8h9"/></svg>
      </button>
      <input #field class="stepper-input" type="number" inputmode="numeric" autocomplete="off"
             [id]="inputId() || null" [attr.name]="name() || null" [attr.aria-label]="label() || null"
             [attr.aria-describedby]="describedBy() || null" [attr.autofocus]="autofocus() ? '' : null" [attr.aria-invalid]="outOfRange() || null" dir="ltr"
             [min]="min() ?? null" [max]="max() ?? null" [step]="step()" [disabled]="isDisabled()"
             [value]="display()" (input)="onInput(field.value)" (change)="commit()" (blur)="onBlur()">
      <button type="button" class="stepper-btn" tabindex="-1" data-step="up"
              [disabled]="isDisabled() || atMax()" (click)="nudge(1)"
              [attr.aria-label]="t('common.stepper.increase')" [attr.aria-controls]="inputId() || null">
        <svg viewBox="0 0 16 16" aria-hidden="true"><path d="M3.5 8h9M8 3.5v9"/></svg>
      </button>
    </ng-container>
  `,
})
export class NumberStepperComponent implements ControlValueAccessor {
  readonly min = input<number | null | undefined>(null);
  readonly max = input<number | null | undefined>(null);
  readonly step = input(1);
  /** The id of the inner field, so a `<label for>` (and existing selectors) still find it. */
  readonly inputId = input<string>('');
  readonly name = input<string>('');
  /** Accessible name when there is no `<label for>` (e.g. a quantity in a table row). */
  readonly label = input<string>('');
  readonly describedBy = input<string>('');
  /** Marks the field [autofocus], which appDialog focuses when the dialog opens. */
  readonly autofocus = input(false, { transform: booleanAttribute });
  /** The smaller size used inside table rows and the POS cart. */
  readonly compact = input(false, { transform: booleanAttribute });
  readonly disabled = input(false, { transform: booleanAttribute });
  /** Pull a typed value back into min..max when the field is left (off by default, see above). */
  readonly clamp = input(false, { transform: booleanAttribute });

  private readonly field = viewChild.required<ElementRef<HTMLInputElement>>('field');
  private readonly value = signal<number | null>(null);
  private readonly formDisabled = signal(false);

  readonly display = computed(() => this.value() ?? '');
  readonly isDisabled = computed(() => this.disabled() || this.formDisabled());
  readonly atMin = computed(() => { const v = this.value(), m = this.min(); return m != null && v != null && v <= m; });
  readonly atMax = computed(() => { const v = this.value(), m = this.max(); return m != null && v != null && v >= m; });
  readonly outOfRange = computed(() => {
    const v = this.value(), min = this.min(), max = this.max();
    return v != null && ((min != null && v < min) || (max != null && v > max));
  });

  private onChange: (value: number | null) => void = () => {};
  private onTouched: () => void = () => {};

  writeValue(value: number | string | null | undefined): void {
    const n = value === null || value === undefined || value === '' ? null : Number(value);
    this.value.set(n !== null && Number.isFinite(n) ? n : null);
  }
  registerOnChange(fn: (value: number | null) => void): void { this.onChange = fn; }
  registerOnTouched(fn: () => void): void { this.onTouched = fn; }
  setDisabledState(disabled: boolean): void { this.formDisabled.set(disabled); }

  /** − / +: one step from the current value (from the minimum, or 0, when the field is empty). */
  nudge(direction: 1 | -1): void {
    const start = this.value() ?? this.min() ?? 0;
    const next = this.value() === null && direction === 1 ? start : start + direction * this.step();
    this.set(this.bound(next));
  }

  /** Typing: passed on as typed, so a form sees partial input; bounds are applied on leave. */
  onInput(raw: string): void {
    const n = raw.trim() === '' ? null : Number(raw);
    const v = n !== null && Number.isFinite(n) ? n : null;
    this.value.set(v);
    this.onChange(v);
  }

  commit(): void {
    const v = this.value();
    if (v === null || !this.clamp()) return;
    const clamped = this.bound(v);
    if (clamped !== v) this.set(clamped);
    // The page may have clamped the model to the same value it already held (so no writeValue):
    // show what the field holds.
    else this.field().nativeElement.value = String(v);
  }

  onBlur(): void {
    this.commit();
    this.onTouched();
  }

  private set(v: number): void {
    this.value.set(v);
    this.field().nativeElement.value = String(v);
    this.onChange(v);
  }

  private bound(v: number): number {
    const min = this.min(), max = this.max();
    if (min != null && v < min) return min;
    if (max != null && v > max) return max;
    return v;
  }
}
