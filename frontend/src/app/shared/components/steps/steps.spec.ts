import { TestBed } from '@angular/core/testing';

import { Steps } from './steps';

describe('Steps', () => {
  it('PasoDos_MarcaElPasoActualYMuestraPasoNDeTres', async () => {
    await TestBed.configureTestingModule({ imports: [Steps] }).compileComponents();
    const fixture = TestBed.createComponent(Steps);
    fixture.componentRef.setInput('current', 2);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelectorAll('li').length).toBe(3);
    expect(el.querySelector('li[aria-current="step"]')?.textContent).toContain('Revisar cotización');
    expect(el.querySelector('.compact-text')?.textContent).toContain('Paso 2 de 3');
  });
});
