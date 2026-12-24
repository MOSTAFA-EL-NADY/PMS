import { AfterViewInit, Directive, ElementRef, HostListener, OnChanges, OnDestroy, SimpleChanges, inject, input, output } from '@angular/core';

const FOCUSABLE =
  'a[href], button:not([disabled]), input:not([disabled]):not([type="hidden"]), select:not([disabled]), textarea:not([disabled]), [tabindex]:not([tabindex="-1"])';
const FIELDS = 'input:not([disabled]):not([type="hidden"]):not([type="checkbox"]):not([type="radio"]):not([type="file"]), select:not([disabled]), textarea:not([disabled])';

let nextId = 0;

/**
 * Put on every `.modal-panel`. Gives the dialog its accessibility contract in one place:
 * role="dialog" + aria-modal (unless the template set a role, e.g. alertdialog), aria-labelledby
 * pointing at its `.modal-title`, focus moved in on open (an [autofocus] element, else the first
 * field, else the first button) and back to the opener on close, Tab kept inside, and Escape
 * emitting `dialogClose` — only for the top-most dialog, so a dialog opened from a dialog closes alone.
 *
 * A dialog with steps passes the current one as `[dialogStep]`: the button that moved on is gone with
 * its step, so focus goes into the new one the same way it did on open.
 *
 *   <div class="modal-panel" appDialog (dialogClose)="close()"> … </div>
 */
@Directive({ selector: '[appDialog]', standalone: true })
export class DialogDirective implements AfterViewInit, OnChanges, OnDestroy {
  /** The step a multi-step dialog shows. */
  readonly dialogStep = input<unknown>();

  /** Escape was pressed while this is the top-most dialog. */
  readonly dialogClose = output<void>();

  private static readonly open: DialogDirective[] = [];
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef).nativeElement;
  private readonly opener = document.activeElement as HTMLElement | null;

  ngAfterViewInit(): void {
    DialogDirective.open.push(this);
    if (!this.host.hasAttribute('role')) this.host.setAttribute('role', 'dialog');
    this.host.setAttribute('aria-modal', 'true');
    if (!this.host.hasAttribute('aria-labelledby') && !this.host.hasAttribute('aria-label')) {
      const title = this.host.querySelector<HTMLElement>('.modal-title');
      if (title) {
        title.id ||= `dialog-title-${++nextId}`;
        this.host.setAttribute('aria-labelledby', title.id);
      }
    }
    this.focusInside();
  }

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['dialogStep'] && !changes['dialogStep'].firstChange) this.focusInside();
  }

  /** After the render, so @if/@for content inside the panel exists. Focus already in the panel stays. */
  private focusInside(): void {
    setTimeout(() => {
      if (this.host.contains(document.activeElement)) return;
      const target =
        this.host.querySelector<HTMLElement>('[autofocus]') ??
        this.host.querySelector<HTMLElement>(`.modal-body ${FIELDS}`) ??
        this.host.querySelector<HTMLElement>(`.modal-body button:not([disabled]), .modal-footer button:not([disabled])`) ??
        this.host.querySelector<HTMLElement>(FOCUSABLE);
      target?.focus();
    });
  }

  ngOnDestroy(): void {
    const stack = DialogDirective.open;
    const i = stack.indexOf(this);
    if (i >= 0) stack.splice(i, 1);
    // Only give focus back if it is still in the dialog (or nowhere). Change detection can run a
    // frame after the click that closed it, by when the page may already have moved focus on —
    // e.g. the POS puts it back in the scan bar, and a scanner is already typing there.
    const active = document.activeElement;
    const focusLeft = active && active !== document.body && !this.host.contains(active);
    if (!focusLeft && this.opener?.isConnected) this.opener.focus();
  }

  private get isTop(): boolean {
    const stack = DialogDirective.open;
    return stack[stack.length - 1] === this;
  }

  @HostListener('document:keydown.escape', ['$event'])
  onEscape(event: Event): void {
    if (!this.isTop || event.defaultPrevented) return;
    event.preventDefault();
    this.dialogClose.emit();
  }

  @HostListener('keydown.tab', ['$event'])
  @HostListener('keydown.shift.tab', ['$event'])
  trapTab(event: Event): void {
    const items = Array.from(this.host.querySelectorAll<HTMLElement>(FOCUSABLE)).filter(el => el.offsetParent !== null);
    if (!items.length) return;
    const first = items[0];
    const last = items[items.length - 1];
    const back = (event as KeyboardEvent).shiftKey;
    if (back && document.activeElement === first) {
      event.preventDefault();
      last.focus();
    } else if (!back && document.activeElement === last) {
      event.preventDefault();
      first.focus();
    }
  }

  /** True while any dialog is open — lets page-level shortcuts (e.g. the POS) stand down. */
  static anyOpen(): boolean {
    return DialogDirective.open.length > 0;
  }
}
