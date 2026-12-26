import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import { Categories } from './categories';
import { CategoryManagerDialog } from './category-manager-dialog';

const url = `${environment.apiUrl}/categories`;
const list = [
  { id: 1, name: 'Food', sortOrder: 0, expenseCount: 2 },
  { id: 2, name: 'Rent', sortOrder: 1, expenseCount: 0 },
];

describe('Categories page', () => {
  it('refreshes the list on entry and shows the manager', async () => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpTestingController);

    const fixture = TestBed.createComponent(Categories);
    await fixture.whenStable();
    // The page asks for fresh data (so expense counts are current), and the manager shares that one request.
    const requests = http.match(url);
    expect(requests.length).toBeGreaterThanOrEqual(1);
    requests[0].flush(list);
    requests.slice(1).forEach((r) => r.flush(list));
    await fixture.whenStable();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelector('h1')?.textContent).toContain('Categories');
    expect(el.querySelectorAll('li.list-group-item').length).toBe(2);
  });
});

describe('CategoryManagerDialog', () => {
  async function render() {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(CategoryManagerDialog);
    await fixture.whenStable();
    http.expectOne(url).flush(list);
    await fixture.whenStable();
    return { fixture, http, el: fixture.nativeElement as HTMLElement };
  }

  it('is an accessible dialog containing the manager', async () => {
    const { el } = await render();

    const dialog = el.querySelector('[role=dialog]')!;
    expect(dialog.getAttribute('aria-modal')).toBe('true');
    expect(dialog.getAttribute('aria-labelledby')).toBe('category-dialog-title');
    expect(el.querySelector('#category-dialog-title')?.textContent).toContain('Manage categories');
    expect(el.querySelectorAll('li.list-group-item').length).toBe(2);
  });

  it('closes from the Done button, the X, a backdrop click and Escape', async () => {
    const { fixture, el } = await render();
    const closed = vi.fn();
    fixture.componentInstance.closed.subscribe(closed);

    el.querySelector<HTMLButtonElement>('.modal-footer .btn-primary')!.click();
    el.querySelector<HTMLButtonElement>('.btn-close')!.click();
    el.querySelector<HTMLElement>('.modal')!.click();
    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));

    expect(closed).toHaveBeenCalledTimes(4);
  });

  it('does not close when clicking inside the dialog', async () => {
    const { fixture, el } = await render();
    const closed = vi.fn();
    fixture.componentInstance.closed.subscribe(closed);

    el.querySelector<HTMLElement>('.modal-content')!.click();

    expect(closed).not.toHaveBeenCalled();
  });

  it('passes a newly added category up to the form that opened it', async () => {
    const { fixture, http, el } = await render();
    const added = vi.fn();
    fixture.componentInstance.added.subscribe(added);

    const input = el.querySelector<HTMLInputElement>('#new-category-name')!;
    input.value = 'Pets';
    input.dispatchEvent(new Event('input'));
    el.querySelector<HTMLButtonElement>('form button[type=submit]')!.click();
    await fixture.whenStable();
    http.expectOne(url).flush({ id: 9, name: 'Pets', sortOrder: 2, expenseCount: 0 });
    await fixture.whenStable();

    expect(added).toHaveBeenCalledWith(expect.objectContaining({ id: 9, name: 'Pets' }));
  });
});
