import { TestBed } from '@angular/core/testing';

import { EMAIL_KEY, RememberedEmailStore } from './remembered-email.store';

describe('RememberedEmailStore', () => {
  let store: RememberedEmailStore;

  beforeEach(() => {
    sessionStorage.clear();
    localStorage.clear();
    store = TestBed.inject(RememberedEmailStore);
  });

  it('guarda solo el correo, en sessionStorage y con la clave pp.email', () => {
    store.set('proveedor1@demo.test');
    expect(sessionStorage.getItem(EMAIL_KEY)).toBe('proveedor1@demo.test');
    expect(EMAIL_KEY).toBe('pp.email');
    expect(localStorage.length).toBe(0);
    expect(store.get()).toBe('proveedor1@demo.test');
  });

  it('clear borra el correo', () => {
    store.set('a@demo.test');
    store.clear();
    expect(store.get()).toBeNull();
  });
});
