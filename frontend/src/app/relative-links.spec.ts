import { Component } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { RouterLink, provideRouter } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';

@Component({ imports: [RouterLink], template: '<a id="to-detail" [routerLink]="[\'abc\']">Ver</a>' })
class ListStub {}

@Component({ imports: [RouterLink], template: '<a id="back" routerLink="../">Volver</a>' })
class DetailStub {}

/** Los enlaces relativos de la lista y el detalle de negociaciones sirven en /provider y en /operation. */
describe('enlaces relativos de negociaciones', () => {
  const area = (path: string) => ({
    path,
    children: [
      { path: 'negotiations', children: [{ path: '', component: ListStub }, { path: ':id', component: DetailStub }] },
    ],
  });

  beforeEach(() => TestBed.configureTestingModule({ providers: [provideRouter([area('provider'), area('operation')])] }));

  it.each(['provider', 'operation'])('%s_ListaEnlazaAlDetalleYElDetalleVuelveALaLista', async (prefix) => {
    const harness = await RouterTestingHarness.create(`/${prefix}/negotiations`);
    expect(harness.routeNativeElement!.querySelector('#to-detail')!.getAttribute('href')).toBe(`/${prefix}/negotiations/abc`);
    await harness.navigateByUrl(`/${prefix}/negotiations/abc`);
    expect(harness.routeNativeElement!.querySelector('#back')!.getAttribute('href')).toBe(`/${prefix}/negotiations`);
  });
});