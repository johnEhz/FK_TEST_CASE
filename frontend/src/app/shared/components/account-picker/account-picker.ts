import { ChangeDetectionStrategy, Component, ElementRef, computed, inject, input, model } from '@angular/core';

import { Role } from '../../../core/api/models';
import { RolePipe } from '../../pipes/role-pipe';

/** Cuenta de demostración que se ofrece en la lista. Una cuenta puede tener varios roles. */
export interface AccountOption {
  email: string;
  roles: Role[];
}

/**
 * Selector de cuenta (radiogroup con tabindex móvil) y, si la cuenta tiene más de un rol, selector segmentado de rol.
 * Presentación pura: no llama a la API.
 */
@Component({
  selector: 'app-account-picker',
  imports: [RolePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './account-picker.html',
  styleUrl: './account-picker.css',
})
export class AccountPicker {
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);

  readonly accounts = input.required<AccountOption[]>();
  readonly email = model('');
  readonly role = model<Role | null>(null);

  readonly current = computed(() => this.accounts().find((a) => a.email === this.email()) ?? null);
  /** El rol efectivo: el elegido si la cuenta lo tiene; si no, el primero de la cuenta. */
  readonly activeRole = computed(() => {
    const c = this.current();
    const r = this.role();
    return c && r && c.roles.includes(r) ? r : (c?.roles[0] ?? null);
  });
  /** Solo una opción recibe el foco con Tab; si no hay elegida, la primera. */
  readonly tabEmail = computed(() => this.current()?.email ?? this.accounts()[0]?.email ?? '');

  initials(email: string): string {
    const local = email.split('@')[0] ?? '';
    const digit = /\d+$/.exec(local)?.[0] ?? '';
    return (local.slice(0, digit ? 1 : 2) + digit).toUpperCase();
  }

  selectAccount(a: AccountOption): void {
    this.email.set(a.email);
    this.role.set(a.roles[0]);
  }

  selectRole(r: Role): void {
    this.role.set(r);
  }

  onAccountKey(ev: KeyboardEvent): void {
    this.move(ev, this.accounts().map((a) => a.email), this.email(), '.acct', (e) => {
      const a = this.accounts().find((x) => x.email === e);
      if (a) this.selectAccount(a);
    });
  }

  onRoleKey(ev: KeyboardEvent): void {
    const roles = this.current()?.roles ?? [];
    this.move(ev, roles, this.activeRole(), '.seg', (r) => this.selectRole(r as Role));
  }

  private move(ev: KeyboardEvent, ids: string[], cur: string | null, sel: string, pick: (id: string) => void): void {
    const delta = ev.key === 'ArrowDown' || ev.key === 'ArrowRight' ? 1 : ev.key === 'ArrowUp' || ev.key === 'ArrowLeft' ? -1 : 0;
    if (!delta || ids.length === 0) return;
    ev.preventDefault();
    const i = Math.max(0, ids.indexOf(cur ?? ''));
    const next = ids[(i + delta + ids.length) % ids.length];
    pick(next);
    // El foco sigue a la selección, como en un radiogroup nativo.
    queueMicrotask(() => this.host.nativeElement.querySelector<HTMLElement>(`${sel}[data-id="${next}"]`)?.focus());
  }
}
