import { ChangeDetectionStrategy, Component, ElementRef, computed, inject, input, model, signal } from '@angular/core';

/** Color del punto de una opción. Nunca es la única señal: siempre va el texto. */
export type SelectTone = 'ok' | 'warn' | 'info' | 'err' | 'muted';

export interface SelectOption {
  value: string;
  label: string;
  tone?: SelectTone;
}

let nextId = 0;

/**
 * Selector propio (combobox + listbox). Teclado: flechas, Home/End, Enter o Espacio, Escape y escribir para buscar.
 * El foco queda en el disparador y la opción activa se anuncia con aria-activedescendant.
 * Presentación pura: sin HttpClient.
 */
@Component({
  selector: 'app-select-field',
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './select-field.html',
  styleUrl: './select-field.css',
  host: { '(document:click)': 'onDocumentClick($event)' },
})
export class SelectField {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly label = input.required<string>();
  readonly options = input.required<SelectOption[]>();
  readonly value = model('');

  readonly uid = `sf-${nextId++}`;
  readonly open = signal(false);
  readonly activeIndex = signal(0);

  readonly selected = computed(() => this.options().find((o) => o.value === this.value()) ?? this.options()[0] ?? null);
  readonly activeId = computed(() => (this.open() ? `${this.uid}-o${this.activeIndex()}` : null));

  private typed = '';
  private typedTimer: ReturnType<typeof setTimeout> | null = null;

  toggle(): void {
    if (this.open()) this.close();
    else this.openMenu();
  }

  onKeydown(ev: KeyboardEvent): void {
    const n = this.options().length;
    if (n === 0) return;
    switch (ev.key) {
      case 'ArrowDown':
      case 'ArrowUp': {
        ev.preventDefault();
        if (!this.open()) this.openMenu();
        else this.setActive(this.activeIndex() + (ev.key === 'ArrowDown' ? 1 : -1));
        return;
      }
      case 'Home':
      case 'End': {
        ev.preventDefault();
        if (!this.open()) this.openMenu();
        this.setActive(ev.key === 'Home' ? 0 : n - 1);
        return;
      }
      case 'Enter':
      case ' ': {
        ev.preventDefault();
        if (this.open()) this.choose(this.activeIndex());
        else this.openMenu();
        return;
      }
      case 'Escape': {
        if (this.open()) {
          ev.preventDefault();
          this.close();
        }
        return;
      }
      case 'Tab': {
        this.close();
        return;
      }
      default: {
        if (ev.key.length === 1 && !ev.ctrlKey && !ev.metaKey && !ev.altKey) this.typeAhead(ev.key);
      }
    }
  }

  choose(index: number): void {
    const o = this.options()[index];
    if (!o) return;
    this.value.set(o.value);
    this.close();
  }

  onDocumentClick(ev: Event): void {
    if (this.open() && !this.host.nativeElement.contains(ev.target as Node)) this.close();
  }

  private openMenu(): void {
    const i = this.options().findIndex((o) => o.value === this.value());
    this.activeIndex.set(Math.max(0, i));
    this.open.set(true);
    this.reveal();
  }

  private close(): void {
    this.open.set(false);
  }

  private setActive(i: number): void {
    const n = this.options().length;
    this.activeIndex.set(Math.min(n - 1, Math.max(0, i)));
    this.reveal();
  }

  /** Busca la siguiente opción cuyo texto empieza con lo escrito. Con el menú cerrado, la elige. */
  private typeAhead(ch: string): void {
    this.typed += ch.toLowerCase();
    if (this.typedTimer) clearTimeout(this.typedTimer);
    this.typedTimer = setTimeout(() => (this.typed = ''), 600);
    const opts = this.options();
    const start = this.open() ? this.activeIndex() : opts.findIndex((o) => o.value === this.value());
    for (let k = 1; k <= opts.length; k++) {
      const i = (Math.max(0, start) + (this.typed.length > 1 ? k - 1 : k)) % opts.length;
      if (opts[i].label.toLowerCase().startsWith(this.typed)) {
        if (this.open()) this.setActive(i);
        else this.choose(i);
        return;
      }
    }
  }

  /** Mantiene visible la opción activa en una lista larga. */
  private reveal(): void {
    queueMicrotask(() => {
      const el = this.host.nativeElement.querySelector<HTMLElement>(`#${this.uid}-o${this.activeIndex()}`);
      el?.scrollIntoView?.({ block: 'nearest' });
    });
  }
}
