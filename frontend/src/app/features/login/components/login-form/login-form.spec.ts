import { ComponentFixture, TestBed } from '@angular/core/testing';

import { LoginCredentials, LoginForm } from './login-form';

describe('LoginForm', () => {
  let fixture: ComponentFixture<LoginForm>;
  const el = () => fixture.nativeElement as HTMLElement;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [LoginForm] }).compileComponents();
    fixture = TestBed.createComponent(LoginForm);
    fixture.componentRef.setInput('users', [
      { email: 'a@demo.test', label: 'Proveedor' },
      { email: 'b@demo.test', label: 'Operador' },
    ]);
    fixture.detectChanges();
    await fixture.whenStable();
  });

  it('submit_ConClave_EmiteUsuarioInicialYClave', async () => {
    const sent: LoginCredentials[] = [];
    fixture.componentInstance.submitted.subscribe((c) => sent.push(c));
    const pwd = el().querySelector<HTMLInputElement>('#password')!;
    pwd.value = 'x';
    pwd.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    await fixture.whenStable();
    el().querySelector('form')!.dispatchEvent(new Event('submit'));
    expect(sent).toEqual([{ email: 'a@demo.test', password: 'x' }]);
  });

  it('submitLabel_Cargando_MuestraIngresando', () => {
    expect(el().querySelector('button')!.textContent).toContain('Ingresar');
    fixture.componentRef.setInput('loading', true);
    fixture.detectChanges();
    expect(el().querySelector('button')!.textContent).toContain('Ingresando…');
    expect(el().querySelector('button')!.disabled).toBe(true);
  });

  it('label_Controles_QuedanAsociados', () => {
    expect(el().querySelector('label[for="email"]')).not.toBeNull();
    expect(el().querySelector('label[for="password"]')).not.toBeNull();
  });
});