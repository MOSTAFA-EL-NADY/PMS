import { Component, computed, inject, input, model } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { LanguageService } from '../../../core/i18n/language.service';
import { LocaleFormatService } from '../../../core/i18n/locale-format.service';
import { TimeZoneService } from '../../../core/time/time-zone.service';
import { offsetMinutes } from '../../../core/time/zoned-date';

/**
 * Picks an IANA time zone. Each option reads "localized name — Africa/Cairo (GMT+02:00)", sorted by
 * today's offset; the id itself is data, so the select takes its own direction (`dir="auto"`).
 */
@Component({
  selector: 'app-time-zone-select',
  standalone: true,
  imports: [FormsModule],
  template: `
    <select class="form-select data" dir="auto" [id]="selectId()" [ngModel]="value()" (ngModelChange)="value.set($event)"
            [disabled]="disabled()" [attr.aria-describedby]="describedBy() || null">
      @for (o of options(); track o.id) { <option [value]="o.id">{{ o.label }}</option> }
    </select>
  `,
})
export class TimeZoneSelectComponent {
  private zones = inject(TimeZoneService);
  private format = inject(LocaleFormatService);
  private language = inject(LanguageService);

  readonly value = model<string>('');
  readonly selectId = input<string>('time-zone');
  readonly disabled = input(false);
  readonly describedBy = input<string | null>(null);

  readonly options = computed(() => {
    this.language.current();
    const current = this.value();
    const ids = this.zones.allZones();
    // A stored zone this browser doesn't list still shows, so the select never blanks it.
    if (current && !ids.includes(current)) ids.unshift(current);
    return ids
      .map(id => ({ id, offset: offsetMinutes(id), label: this.format.timeZoneLabel(id) }))
      .sort((a, b) => a.offset - b.offset || a.id.localeCompare(b.id));
  });
}
