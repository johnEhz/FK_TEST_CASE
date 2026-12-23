import { Component } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { Tooltip } from './tooltip';

@Component({
  imports: [Tooltip],
  template: `<app-tooltip label="Motivos" tipId="why-1"><ul><li>El plazo es menor a 10 días.</li></ul></app-tooltip>`,
})
class Host {}

@Component({
  imports: [Tooltip],
  template: `<app-tooltip label="Info" tipId="ov-1" placement="overlay">Nota</app-tooltip>`,
})
class OverlayHost {}

describe('Tooltip', () => {
  let fixture: ComponentFixture<Host>;
  const el = () => fixture.nativeElement as HTMLElement;
  const btn = () => el().querySelector<HTMLButtonElement>('.info')!;
  const tip = () => el().querySelector<HTMLElement>('[role="tooltip"]')!;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [Host] }).compileComponents();
    fixture = TestBed.createComponent(Host);
    fixture.detectChanges();
  });

  it('render_Cerrado_AsociaElPanelConAriaDescribedby', () => {
    expect(btn().getAttribute('aria-describedby')).toBe('why-1');
    expect(tip().id).toBe('why-1');
    expect(tip().classList.contains('open')).toBe(false);
    expect(tip().textContent).toContain('El plazo es menor a 10 días.');
  });

  it('foco_AbreYBlurCierra', () => {
    btn().dispatchEvent(new Event('focus'));
    fixture.detectChanges();
    expect(tip().classList.contains('open')).toBe(true);
    btn().dispatchEvent(new Event('blur'));
    fixture.detectChanges();
    expect(tip().classList.contains('open')).toBe(false);
  });

  it('teclado_Escape_CierraElPanelAbierto', () => {
    btn().click();
    fixture.detectChanges();
    expect(btn().getAttribute('aria-expanded')).toBe('true');
    btn().dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    fixture.detectChanges();
    expect(btn().getAttribute('aria-expanded')).toBe('false');
  });

  it('hover_EntraAbreYSalirCierra', () => {
    const host = el().querySelector('app-tooltip')!;
    host.dispatchEvent(new Event('mouseenter'));
    fixture.detectChanges();
    expect(tip().classList.contains('open')).toBe(true);
    host.dispatchEvent(new Event('mouseleave'));
    fixture.detectChanges();
    expect(tip().classList.contains('open')).toBe(false);
  });

  it('toque_ClicAlternaYClicFueraCierra', () => {
    btn().click();
    fixture.detectChanges();
    expect(tip().classList.contains('open')).toBe(true);
    document.body.click();
    fixture.detectChanges();
    expect(tip().classList.contains('open')).toBe(false);
  });

  it('clic_ConPanelAbiertoPorFoco_NoLoCierraYSegundoClicSi', () => {
    btn().dispatchEvent(new Event('focus'));
    fixture.detectChanges();
    btn().click();
    fixture.detectChanges();
    expect(btn().getAttribute('aria-expanded')).toBe('true');
    btn().click();
    fixture.detectChanges();
    expect(btn().getAttribute('aria-expanded')).toBe('false');
  });

  it('clic_ConPanelAbiertoPorHover_NoLoCierra', () => {
    el().querySelector('app-tooltip')!.dispatchEvent(new Event('mouseenter'));
    fixture.detectChanges();
    btn().click();
    fixture.detectChanges();
    expect(tip().classList.contains('open')).toBe(true);
  });

  it('panel_Abierto_EstaEnElFlujoYNoFlotaSobreElContenido', () => {
    expect(getComputedStyle(tip()).display).toBe('none');
    btn().click();
    fixture.detectChanges();
    expect(getComputedStyle(tip()).display).toBe('block');
    expect(['', 'static']).toContain(getComputedStyle(tip()).position);
    expect(el().querySelector('app-tooltip')!.classList.contains('is-open')).toBe(true);
  });

  it('r01_ElHostNoTieneCajaPropia_ElIconoNoCambiaDeLugarAlAbrir', () => {
    const host = el().querySelector('app-tooltip') as HTMLElement;
    expect(getComputedStyle(host).display).toBe('contents');
    btn().click();
    fixture.detectChanges();
    expect(getComputedStyle(host).display).toBe('contents');
  });

  it('overlay_PanelAbierto_FlotaSobreElContenidoSinOcuparEspacio', () => {
    const over = TestBed.createComponent(OverlayHost);
    over.detectChanges();
    const root = over.nativeElement as HTMLElement;
    const host = root.querySelector('app-tooltip') as HTMLElement;
    root.querySelector<HTMLButtonElement>('.info')!.click();
    over.detectChanges();
    const panel = root.querySelector<HTMLElement>('[role="tooltip"]')!;
    expect(host.classList.contains('overlay')).toBe(true);
    expect(getComputedStyle(panel).position).toBe('absolute');
    expect(getComputedStyle(panel).display).toBe('block');
  });

  it('overlay_AlAbrir_FijaAnchoDisponibleYNoMarcaArribaSiHayEspacio', () => {
    const over = TestBed.createComponent(OverlayHost);
    over.detectChanges();
    const root = over.nativeElement as HTMLElement;
    const host = root.querySelector('app-tooltip') as HTMLElement;
    root.querySelector<HTMLButtonElement>('.info')!.click();
    over.detectChanges();
    expect(host.style.getPropertyValue('--tip-room')).toMatch(/^\d+px$/);
    expect(host.classList.contains('up')).toBe(false);
  });

  it('inline_AlAbrir_NoFijaAnchoNiArriba', () => {
    btn().dispatchEvent(new Event('focus'));
    fixture.detectChanges();
    const host = el().querySelector('app-tooltip') as HTMLElement;
    expect(host.classList.contains('up')).toBe(false);
    expect(host.classList.contains('overlay')).toBe(false);
  });
});