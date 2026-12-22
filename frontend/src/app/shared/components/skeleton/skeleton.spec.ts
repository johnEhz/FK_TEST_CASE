import { TestBed } from '@angular/core/testing';

import { Skeleton } from './skeleton';

describe('Skeleton', () => {
  it('render_FilasYColumnas_DibujaLasBarrasPedidasOcultasParaLectores', async () => {
    await TestBed.configureTestingModule({ imports: [Skeleton] }).compileComponents();
    const f = TestBed.createComponent(Skeleton);
    f.componentRef.setInput('rows', 3);
    f.componentRef.setInput('cols', 2);
    f.detectChanges();
    const el = f.nativeElement as HTMLElement;
    expect(el.querySelectorAll('.sk-row').length).toBe(3);
    expect(el.querySelectorAll('.sk-bar').length).toBe(6);
    expect(el.querySelector('.sk')!.getAttribute('aria-hidden')).toBe('true');
  });
});
