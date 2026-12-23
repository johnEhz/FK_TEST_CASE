import { ComponentFixture, TestBed } from '@angular/core/testing';

import { LoginCredentials, LoginForm } from './login-form';

describe('LoginForm', () => {
  let fixture: ComponentFixture<LoginForm>;
  const el = () => fixture.nativeElement as HTMLElement;
  const input = (id: string) => el().querySelector<HTMLInputElement>('#' + id)!;
  const submitBtn = () => el().querySelector<HTMLButtonElement>('button[type="submit"]')!;

  async function create(initialEmail: string | null = null): Promise<void> {
    await TestBed.configureTestingModule({ imports: [LoginForm] }).compileComponents();
    fixture = TestBed.createComponent(LoginForm);
    fixture.componentRef.setInput('initialEmail', initialEmail);
    fixture.detectChanges();
    await fixture.whenStable();
  }

  async function type(id: string, value: string): Promise<void> {
    input(id).value = value;
    input(id).dispatchEvent(new Event('input'));
    fixture.detectChanges();
    await fixture.whenStable();
  }

  it('render_SinCuentasPrecargadas_CorreoVacioYCasillaDesmarcada', async () => {
    await create();
    expect(input('email').value).toBe('');
    expect(input('remember').checked).toBe(false);
    expect(input('email').getAttribute('autocomplete')).toBe('username');
    expect(input('password').getAttribute('autocomplete')).toBe('current-password');
  });

  it('render_ConCorreoRecordado_LoRellenaYMarcaLaCasilla', async () => {
    await create('proveedor1@demo.test');
    expect(input('email').value).toBe('proveedor1@demo.test');
    expect(input('remember').checked).toBe(true);
  });

  it('submit_EmiteCorreoClaveYCasilla_SinRol', async () => {
    await create();
    const sent: LoginCredentials[] = [];
    fixture.componentInstance.submitted.subscribe((c) => sent.push(c));
    await type('email', ' a@demo.test ');
    await type('password', 'x');
    el().querySelector('form')!.dispatchEvent(new Event('submit'));
    expect(sent).toEqual([{ email: 'a@demo.test', password: 'x', remember: false }]);
  });

  it('casilla_Cambiar_EmiteRememberChange', async () => {
    await create();
    const sent: boolean[] = [];
    fixture.componentInstance.rememberChange.subscribe((v) => sent.push(v));
    input('remember').click();
    input('remember').click();
    expect(sent).toEqual([true, false]);
  });

  it('submitLabel_Cargando_MuestraIngresandoYDeshabilita', async () => {
    await create();
    expect(submitBtn().textContent).toContain('Ingresar');
    fixture.componentRef.setInput('loading', true);
    fixture.detectChanges();
    expect(submitBtn().textContent).toContain('Ingresando…');
    expect(submitBtn().disabled).toBe(true);
  });

  it('espera429_DeshabilitaElBotonYMuestraLosSegundos', async () => {
    await create();
    await type('email', 'a@demo.test');
    await type('password', 'x');
    fixture.componentRef.setInput('waitSeconds', 30);
    fixture.detectChanges();
    expect(submitBtn().textContent).toContain('Espere 30 s');
    expect(submitBtn().disabled).toBe(true);
    const sent: LoginCredentials[] = [];
    fixture.componentInstance.submitted.subscribe((c) => sent.push(c));
    fixture.componentInstance.submit();
    expect(sent).toEqual([]);
  });

  it('label_Controles_QuedanAsociados', async () => {
    await create();
    for (const id of ['email', 'password', 'remember']) expect(el().querySelector(`label[for="${id}"]`)).not.toBeNull();
  });
});
