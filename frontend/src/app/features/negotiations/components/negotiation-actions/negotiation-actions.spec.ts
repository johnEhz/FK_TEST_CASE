import { ComponentFixture, TestBed } from '@angular/core/testing';

import { NegotiationAction } from '../../pages/negotiation-detail-page/negotiation-action';
import { NegotiationActions } from './negotiation-actions';

describe('NegotiationActions', () => {
  let fixture: ComponentFixture<NegotiationActions>;
  const buttons = () => Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('button'));

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [NegotiationActions] }).compileComponents();
    fixture = TestBed.createComponent(NegotiationActions);
  });

  it('render_SinPermisos_NoMuestraBotones', () => {
    fixture.detectChanges();
    expect(buttons().length).toBe(0);
  });

  it('click_Proveedor_EmiteCancel', () => {
    fixture.componentRef.setInput('canCancel', true);
    fixture.detectChanges();
    const seen: NegotiationAction[] = [];
    fixture.componentInstance.requested.subscribe((a) => seen.push(a));
    buttons()[0].click();
    expect(seen).toEqual(['cancel']);
  });

  it('click_Operador_EmiteRetryYClose', () => {
    fixture.componentRef.setInput('canOperate', true);
    fixture.detectChanges();
    const seen: NegotiationAction[] = [];
    fixture.componentInstance.requested.subscribe((a) => seen.push(a));
    buttons().forEach((b) => b.click());
    expect(seen).toEqual(['retry', 'close']);
  });

  it('render_Ocupado_DeshabilitaBotones', () => {
    fixture.componentRef.setInput('canCancel', true);
    fixture.componentRef.setInput('busy', true);
    fixture.detectChanges();
    expect(buttons()[0].disabled).toBe(true);
  });
});