import { TestBed } from '@angular/core/testing';

import { filenameFrom } from './content-disposition';
import { FileSaver } from './file-saver';

describe('filenameFrom', () => {
  it('ComillasDobles', () => {
    expect(filenameFrom('attachment; filename="negociacion-abc.pdf"')).toBe('negociacion-abc.pdf');
  });

  it('SinComillas_YFilenameStar', () => {
    expect(filenameFrom('attachment; filename=negociaciones-todas-2026-12-22.pdf')).toBe('negociaciones-todas-2026-12-22.pdf');
    expect(filenameFrom("attachment; filename*=UTF-8''negociaci%C3%B3n.pdf")).toBe('negociación.pdf');
  });

  it('SinCabeceraOVacia_DevuelveNull_YNoAceptaRutas', () => {
    expect(filenameFrom(null)).toBeNull();
    expect(filenameFrom('attachment')).toBeNull();
    expect(filenameFrom('attachment; filename="../../x.pdf"')).toBe('x.pdf');
  });
});

describe('FileSaver', () => {
  afterEach(() => vi.restoreAllMocks());

  it('Save_CreaElUrl_DescargaConElNombre_YLoRevoca', async () => {
    const create = vi.spyOn(URL, 'createObjectURL').mockReturnValue('blob:x');
    const revoke = vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => undefined);
    let clicked: HTMLAnchorElement | null = null;
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (this: HTMLAnchorElement) {
      clicked = this;
    });
    const blob = new Blob(['%PDF']);
    TestBed.inject(FileSaver).save(blob, 'a.pdf');
    expect(create).toHaveBeenCalledWith(blob);
    expect(clicked!.download).toBe('a.pdf');
    expect(clicked!.getAttribute('href')).toBe('blob:x');
    expect(document.body.contains(clicked)).toBe(false);
    await new Promise((r) => setTimeout(r));
    expect(revoke).toHaveBeenCalledWith('blob:x');
  });
});
