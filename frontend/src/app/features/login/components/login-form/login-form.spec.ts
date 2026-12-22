import { ComponentFixture, TestBed } from '@angular/core/testing';

import { LoginCredentials, LoginForm } from './login-form';

describe('LoginForm', () => {
  let fixture: ComponentFixture<LoginForm>;
  const el = () => fixture.nativeElement as HTMLElement;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [LoginForm] }).compileComponents();
    fixture = TestBed.createComponent(LoginForm);
    fixture.componentRef.setInput('users', [
      { email: 'a@demo.test', roles: ['SUPPLIER'] },
      { email: 'b@demo.test', roles: ['OPERATOR'] },
    ]);
    fixture.detectChanges();
    await fixture.whenStable();
  });

  async function typePassword(value: string) {
    const pwd = el().querySelector<HTMLInputElement>('#password')!;
    pwd.value = value;
    pwd.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    await fixture.whenStable();
  }

  it('submit_ConClave_EmiteUsuarioInicialRolYClave', async () => {
    const sent: LoginCredentials[] = [];
    fixture.componentInstance.submitted.subscribe((c) => sent.push(c));
    await typePassword('x');
    el().querySelector('form')!.dispatchEvent(new Event('submit'));
    expect(sent).toEqual([{ email: 'a@demo.test', password: 'x', role: 'SUPPLIER' }]);
  });

  it('submit_OtraCuentaElegida_EmiteEsaCuenta', async () => {
    const sent: LoginCredentials[] = [];
    fixture.componentInstance.submitted.subscribe((c) => sent.push(c));
    el().querySelectorAll<HTMLElement>('.acct')[1].click();
    await typePassword('y');
    el().querySelector('form')!.dispatchEvent(new Event('submit'));
    expect(sent).toEqual([{ email: 'b@demo.test', password: 'y', role: 'OPERATOR' }]);
  });

  it('submitLabel_Cargando_MuestraIngresando', () => {
    const btn = () => el().querySelector<HTMLButtonElement>('button[type="submit"]')!;
    expect(btn().textContent).toContain('Ingresar');
    fixture.componentRef.setInput('loading', true);
    fixture.detectChanges();
    expect(btn().textContent).toContain('Ingresando…');
    expect(btn().disabled).toBe(true);
  });

  it('label_Controles_QuedanAsociados', () => {
    expect(el().querySelector('[role="radiogroup"][aria-label]')).not.toBeNull();
    expect(el().querySelector('label[for="password"]')).not.toBeNull();
  });
});
