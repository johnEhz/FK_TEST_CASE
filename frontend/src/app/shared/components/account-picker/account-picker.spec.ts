import { ComponentFixture, TestBed } from '@angular/core/testing';

import { AccountOption, AccountPicker } from './account-picker';

describe('AccountPicker', () => {
  let fixture: ComponentFixture<AccountPicker>;
  const el = () => fixture.nativeElement as HTMLElement;
  const radios = () => Array.from(el().querySelectorAll<HTMLElement>('.acct'));

  async function setup(accounts: AccountOption[], email = accounts[0].email) {
    await TestBed.configureTestingModule({ imports: [AccountPicker] }).compileComponents();
    fixture = TestBed.createComponent(AccountPicker);
    fixture.componentRef.setInput('accounts', accounts);
    fixture.componentRef.setInput('email', email);
    fixture.detectChanges();
  }

  const single: AccountOption[] = [
    { email: 'proveedor1@demo.test', roles: ['SUPPLIER'] },
    { email: 'operador@demo.test', roles: ['OPERATOR'] },
  ];

  it('render_CuentasConUnRol_MuestraRadiosInsigniaYSinSegmentado', async () => {
    await setup(single);
    expect(radios().length).toBe(2);
    expect(radios()[0].getAttribute('aria-checked')).toBe('true');
    expect(radios()[1].getAttribute('aria-checked')).toBe('false');
    expect(radios()[1].textContent).toContain('Operador');
    expect(el().querySelector('.segmented')).toBeNull();
  });

  it('teclado_FlechaAbajo_SeleccionaLaSiguienteCuenta', async () => {
    await setup(single);
    radios()[0].dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown', bubbles: true }));
    fixture.detectChanges();
    expect(fixture.componentInstance.email()).toBe('operador@demo.test');
    expect(fixture.componentInstance.role()).toBe('OPERATOR');
    expect(radios()[1].getAttribute('tabindex')).toBe('0');
    expect(radios()[0].getAttribute('tabindex')).toBe('-1');
  });

  it('render_CuentaConVariosRoles_MuestraSegmentadoYCambiaRol', async () => {
    await setup([{ email: 'multi@demo.test', roles: ['SUPPLIER', 'OPERATOR'] }]);
    const segs = Array.from(el().querySelectorAll<HTMLElement>('.seg'));
    expect(el().textContent).toContain('Entrar como:');
    expect(segs.length).toBe(2);
    expect(segs[0].getAttribute('aria-checked')).toBe('true');
    segs[1].click();
    fixture.detectChanges();
    expect(fixture.componentInstance.role()).toBe('OPERATOR');
  });
});
