import { ComponentFixture, TestBed } from '@angular/core/testing';

import { Role } from '../../../core/api/models';
import { RoleSwitcher } from './role-switcher';

describe('RoleSwitcher', () => {
  let fixture: ComponentFixture<RoleSwitcher>;
  const el = () => fixture.nativeElement as HTMLElement;

  async function setup(roles: Role[], active: Role) {
    await TestBed.configureTestingModule({ imports: [RoleSwitcher] }).compileComponents();
    fixture = TestBed.createComponent(RoleSwitcher);
    fixture.componentRef.setInput('roles', roles);
    fixture.componentRef.setInput('active', active);
    fixture.detectChanges();
  }

  it('render_UnSoloRol_NoMuestraNada', async () => {
    await setup(['SUPPLIER'], 'SUPPLIER');
    expect(el().querySelector('.switcher')).toBeNull();
  });

  it('click_OtroRol_EmiteElRolPedido', async () => {
    await setup(['SUPPLIER', 'OPERATOR'], 'SUPPLIER');
    const sent: Role[] = [];
    fixture.componentInstance.changed.subscribe((r) => sent.push(r));
    const [sup, op] = Array.from(el().querySelectorAll<HTMLButtonElement>('.seg'));
    expect(sup.getAttribute('aria-pressed')).toBe('true');
    sup.click();
    op.click();
    expect(sent).toEqual(['OPERATOR']);
  });
});
