import { ComponentFixture, TestBed } from '@angular/core/testing';

import { TimelineEvent } from '../../../../core/api/models';
import { Timeline } from './timeline';

const events: TimelineEvent[] = [
  {
    sequence: 1, occurredAt: '2026-03-02T10:00:00-05:00', type: 'STATE_CHANGE', fromStatus: 'QUOTED', toStatus: 'CONFIRMED',
    actor: 'proveedor1@demo.test', correlationId: 'c-1', note: 'Confirmada por el proveedor.',
  },
  {
    sequence: 2, occurredAt: '2026-03-02T10:01:00-05:00', type: 'AMBIGUITY_DETECTED', actor: 'sistema', correlationId: 'c-2',
    note: 'Tesorería no respondió.', attempt: 2, outcome: 'TIMEOUT',
  },
];

describe('Timeline', () => {
  let fixture: ComponentFixture<Timeline>;
  const el = () => fixture.nativeElement as HTMLElement;

  beforeEach(() => {
    fixture = TestBed.createComponent(Timeline);
    fixture.componentRef.setInput('events', events);
    fixture.detectChanges();
  });

  it('render_UnaLineaPorEvento_ConElDetallePlegado', () => {
    const rows = el().querySelectorAll('li');
    expect(rows.length).toBe(2);
    const details = el().querySelectorAll('details');
    expect(details.length).toBe(2);
    expect(Array.from(details).every((d) => !d.open)).toBe(true);
    expect(rows[0].querySelector('summary')!.textContent).toContain('Cotizada → Confirmada');
    expect(rows[0].querySelector('summary')!.textContent).not.toContain('Confirmada por el proveedor.');
  });

  it('detalle_ContieneNotaActorIntentoYResultado', () => {
    const detail = el().querySelectorAll('.detail')[1].textContent!;
    expect(detail).toContain('Tesorería no respondió.');
    expect(detail).toContain('Actor: sistema');
    expect(detail).toContain('Intento 2');
    expect(detail).toContain('Resultado: TIMEOUT');
  });

  it('ambiguedad_SeMarcaConClaseYTexto', () => {
    expect(el().querySelectorAll('li')[1].classList.contains('timeline-alert')).toBe(true);
    expect(el().querySelectorAll('summary')[1].textContent).toContain('desconocido');
  });

  it('sinEventos_MuestraMensaje', () => {
    fixture.componentRef.setInput('events', []);
    fixture.detectChanges();
    expect(el().textContent).toContain('Aún no hay eventos.');
  });
});
