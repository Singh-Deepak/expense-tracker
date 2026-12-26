import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../../environments/environment';
import { Category } from '../../../core/models/expense.models';
import { ToastService } from '../../../core/services/toast.service';
import { CategoryManager } from './category-manager';

const url = `${environment.apiUrl}/categories`;

const make = (...items: [string, number?][]): Category[] =>
  items.map(([name, expenseCount = 0], i) => ({ id: i + 1, name, sortOrder: i, expenseCount }));

describe('CategoryManager', () => {
  let http: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [CategoryManager],
      providers: [provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
  });

  async function render(list: Category[]) {
    const fixture = TestBed.createComponent(CategoryManager);
    await fixture.whenStable();
    http.expectOne(url).flush(list);
    await fixture.whenStable();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  }

  const rows = (el: HTMLElement) => [...el.querySelectorAll<HTMLElement>('li.list-group-item')];
  const names = (el: HTMLElement) => rows(el).map((r) => r.querySelector('.fw-medium')?.textContent?.trim());
  const button = (el: HTMLElement, label: string) => el.querySelector<HTMLButtonElement>(`[aria-label="${label}"]`)!;
  const toasts = () => TestBed.inject(ToastService).toasts().map((t) => [t.type, t.message]);

  async function typeAndSubmit(fixture: { whenStable: () => Promise<unknown> }, el: HTMLElement, value: string) {
    const input = el.querySelector<HTMLInputElement>('#new-category-name')!;
    input.value = value;
    input.dispatchEvent(new Event('input'));
    el.querySelector<HTMLButtonElement>('form button[type=submit]')!.click();
    await fixture.whenStable();
  }

  const dragEvent = (type: string) => {
    const event = new Event(type, { bubbles: true, cancelable: true });
    Object.assign(event, { dataTransfer: { effectAllowed: '', setData: vi.fn() } });
    return event;
  };

  // ---------- Showing ----------

  it('lists the categories in order with how many expenses use each', async () => {
    const { el } = await render(make(['Food', 3], ['Rent', 1], ['Pets']));

    expect(names(el)).toEqual(['Food', 'Rent', 'Pets']);
    const badges = rows(el).map((r) => r.querySelector('.badge')?.textContent?.trim());
    expect(badges).toEqual(['3 expenses', '1 expense', 'Unused']);
  });

  it('shows a placeholder while loading and an error with retry when loading fails', async () => {
    const fixture = TestBed.createComponent(CategoryManager);
    const el = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
    expect(el.querySelector('[aria-label=Loading]')).not.toBeNull();

    http.expectOne(url).error(new ProgressEvent('error'));
    await fixture.whenStable();
    expect(el.querySelector('.alert-danger')?.textContent).toContain('could not load your categories');

    el.querySelector<HTMLButtonElement>('.alert-danger button')!.click();
    await fixture.whenStable();
    http.expectOne(url).flush(make(['Food']));
    await fixture.whenStable();
    expect(names(el)).toEqual(['Food']);
  });

  // ---------- Add ----------

  it('adds a category, clears the field, confirms with a toast and tells the parent', async () => {
    const { fixture, el } = await render(make(['Food'], ['Rent']));
    const added = vi.fn();
    fixture.componentInstance.added.subscribe(added);

    await typeAndSubmit(fixture, el, '  Pets  ');
    const req = http.expectOne(url);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ name: 'Pets' });
    req.flush({ id: 7, name: 'Pets', sortOrder: 2, expenseCount: 0 });
    await fixture.whenStable();

    expect(names(el)).toEqual(['Food', 'Rent', 'Pets']);
    expect(el.querySelector<HTMLInputElement>('#new-category-name')!.value).toBe('');
    expect(toasts()).toContainEqual(['success', '"Pets" was added.']);
    expect(added).toHaveBeenCalledWith(expect.objectContaining({ id: 7, name: 'Pets' }));
  });

  it('rejects a blank or duplicate name without calling the server', async () => {
    const { fixture, el } = await render(make(['Food'], ['Rent']));

    await typeAndSubmit(fixture, el, '   ');
    expect(el.textContent).toContain('Enter a name.');

    await typeAndSubmit(fixture, el, 'food');
    expect(el.textContent).toContain('You already have a category with this name.');
    http.expectNone(url);
  });

  it('shows a name error returned by the server next to the field', async () => {
    const { fixture, el } = await render(make(['Food']));

    await typeAndSubmit(fixture, el, 'Pets');
    http.expectOne(url).flush({ errors: { name: ['You already have a category with this name.'] } }, { status: 400, statusText: 'Bad Request' });
    await fixture.whenStable();

    expect(el.querySelector('.invalid-feedback')?.textContent).toContain('already have a category');
  });

  // ---------- Rename ----------

  it('renames a category in place: Enter saves, and the new name shows everywhere', async () => {
    const { fixture, el } = await render(make(['Food', 2], ['Rent']));

    button(el, 'Rename Food').click();
    await fixture.whenStable();
    const input = el.querySelector<HTMLInputElement>('#edit-1')!;
    expect(input.value).toBe('Food');
    expect(document.activeElement).toBe(input);

    input.value = 'Groceries';
    input.dispatchEvent(new Event('input'));
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    await fixture.whenStable();

    const req = http.expectOne(`${url}/1`);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toEqual({ name: 'Groceries' });
    req.flush({ id: 1, name: 'Groceries', sortOrder: 0, expenseCount: 2 });
    await fixture.whenStable();

    expect(names(el)).toEqual(['Groceries', 'Rent']);
    expect(el.querySelector('#edit-1')).toBeNull();
    expect(toasts()).toContainEqual(['success', 'Category renamed.']);
  });

  it('cancels a rename with Escape, and sends nothing when the name is unchanged', async () => {
    const { fixture, el } = await render(make(['Food'], ['Rent']));

    button(el, 'Rename Food').click();
    await fixture.whenStable();
    el.querySelector<HTMLInputElement>('#edit-1')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    await fixture.whenStable();
    expect(el.querySelector('#edit-1')).toBeNull();

    button(el, 'Rename Food').click();
    await fixture.whenStable();
    el.querySelector<HTMLInputElement>('#edit-1')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    await fixture.whenStable();

    http.expectNone(`${url}/1`);
    expect(el.querySelector('#edit-1')).toBeNull();
  });

  it('will not rename to a name another category already has', async () => {
    const { fixture, el } = await render(make(['Food'], ['Rent']));

    button(el, 'Rename Food').click();
    await fixture.whenStable();
    const input = el.querySelector<HTMLInputElement>('#edit-1')!;
    input.value = 'RENT';
    input.dispatchEvent(new Event('input'));
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    await fixture.whenStable();

    http.expectNone(`${url}/1`);
    expect(el.querySelector('.invalid-feedback')?.textContent).toContain('already have a category');
  });

  // ---------- Delete ----------

  it('asks for confirmation inline before deleting an unused category', async () => {
    const { fixture, el } = await render(make(['Food'], ['Pets']));

    button(el, 'Delete Pets').click();
    await fixture.whenStable();
    expect(rows(el)[1].textContent).toContain('Delete Pets?');
    http.expectNone(`${url}/2`);

    [...rows(el)[1].querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Delete')!.click();
    await fixture.whenStable();
    const req = http.expectOne(`${url}/2`);
    expect(req.request.method).toBe('DELETE');
    req.flush(null);
    await fixture.whenStable();

    expect(names(el)).toEqual(['Food']);
    expect(toasts()).toContainEqual(['success', '"Pets" was deleted.']);
  });

  it('can back out of a delete', async () => {
    const { fixture, el } = await render(make(['Food'], ['Pets']));

    button(el, 'Delete Pets').click();
    await fixture.whenStable();
    [...rows(el)[1].querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Cancel')!.click();
    await fixture.whenStable();

    expect(names(el)).toEqual(['Food', 'Pets']);
    http.expectNone(`${url}/2`);
  });

  it('does not allow deleting a category that expenses use, and explains why', async () => {
    const { el } = await render(make(['Food', 3], ['Pets']));

    expect(button(el, 'Delete Food').disabled).toBe(true);
    expect(button(el, 'Delete Food').closest('span.btn-group')?.getAttribute('title')).toContain('3 expenses use this category');
    expect(button(el, 'Delete Pets').disabled).toBe(false);
  });

  it('does not allow deleting the last remaining category', async () => {
    const { el } = await render(make(['Food']));

    expect(button(el, 'Delete Food').disabled).toBe(true);
    expect(button(el, 'Delete Food').closest('span.btn-group')?.getAttribute('title')).toContain('at least one category');
  });

  it('shows the server message in a toast when a delete is refused', async () => {
    const { fixture, el } = await render(make(['Food'], ['Pets']));

    button(el, 'Delete Pets').click();
    await fixture.whenStable();
    [...rows(el)[1].querySelectorAll('button')].find((b) => b.textContent?.trim() === 'Delete')!.click();
    await fixture.whenStable();
    http.expectOne(`${url}/2`).flush({ detail: '1 expense uses this category.' }, { status: 409, statusText: 'Conflict' });
    await fixture.whenStable();

    expect(toasts()).toContainEqual(['danger', '1 expense uses this category.']);
    expect(names(el)).toEqual(['Food', 'Pets']);
  });

  // ---------- Reorder with buttons ----------

  it('moves a category down with its arrow button and announces the new position', async () => {
    const { fixture, el } = await render(make(['Food'], ['Rent'], ['Travel']));

    button(el, 'Move Food down').click();
    await fixture.whenStable();

    // Shown at once, before the server answers.
    expect(names(el)).toEqual(['Rent', 'Food', 'Travel']);
    const req = http.expectOne(`${url}/order`);
    expect(req.request.body).toEqual({ categoryIds: [2, 1, 3] });
    req.flush(make(['Rent'], ['Food'], ['Travel']).map((c, i) => ({ ...c, id: [2, 1, 3][i] })));
    await fixture.whenStable();

    expect(el.querySelector('[role=status]')?.textContent).toContain('Food moved to position 2 of 3.');
  });

  it('disables the arrows at the ends of the list', async () => {
    const { el } = await render(make(['Food'], ['Rent'], ['Travel']));

    expect(button(el, 'Move Food up').disabled).toBe(true);
    expect(button(el, 'Move Travel down').disabled).toBe(true);
    expect(button(el, 'Move Rent up').disabled).toBe(false);
  });

  it('locks the controls while a change is being saved', async () => {
    const { fixture, el } = await render(make(['Food'], ['Rent']));

    button(el, 'Move Food down').click();
    await fixture.whenStable();

    expect(button(el, 'Move Rent up').disabled).toBe(true);
    expect(el.querySelector<HTMLButtonElement>('form button[type=submit]')!.disabled).toBe(true);
    expect(rows(el)[0].getAttribute('draggable')).toBe('false');
    http.expectOne(`${url}/order`).flush(make(['Rent'], ['Food']));
  });

  it('goes back to the old order and shows an error when saving the order fails', async () => {
    const { fixture, el } = await render(make(['Food'], ['Rent']));

    button(el, 'Move Food down').click();
    await fixture.whenStable();
    http.expectOne(`${url}/order`).flush({}, { status: 500, statusText: 'Server Error' });
    await fixture.whenStable();

    expect(names(el)).toEqual(['Food', 'Rent']);
    expect(toasts().some(([type]) => type === 'danger')).toBe(true);
  });

  // ---------- Reorder with drag and drop ----------

  it('reorders by dragging a row onto another row', async () => {
    const { fixture, el } = await render(make(['Food'], ['Rent'], ['Travel']));
    const [food, , travel] = rows(el);

    food.dispatchEvent(dragEvent('dragstart'));
    travel.dispatchEvent(dragEvent('dragover'));
    await fixture.whenStable();
    expect(travel.classList).toContain('bg-primary-subtle'); // drop target highlight
    expect(food.classList).toContain('opacity-50'); // the row being dragged
    travel.dispatchEvent(dragEvent('drop'));
    await fixture.whenStable();

    expect(names(el)).toEqual(['Rent', 'Travel', 'Food']);
    expect(http.expectOne(`${url}/order`).request.body).toEqual({ categoryIds: [2, 3, 1] });
  });

  it('does nothing when a row is dropped on itself or the drag is cancelled', async () => {
    const { fixture, el } = await render(make(['Food'], ['Rent']));
    const [food] = rows(el);

    food.dispatchEvent(dragEvent('dragstart'));
    food.dispatchEvent(dragEvent('dragover'));
    food.dispatchEvent(dragEvent('drop'));
    await fixture.whenStable();
    http.expectNone(`${url}/order`);

    rows(el)[1].dispatchEvent(dragEvent('dragstart'));
    rows(el)[1].dispatchEvent(dragEvent('dragend'));
    await fixture.whenStable();
    expect(rows(el).some((r) => r.classList.contains('opacity-50'))).toBe(false);
  });

  it('does not let a row that is being renamed be dragged', async () => {
    const { fixture, el } = await render(make(['Food'], ['Rent']));

    button(el, 'Rename Food').click();
    await fixture.whenStable();

    expect(rows(el)[0].getAttribute('draggable')).toBe('false');
    expect(rows(el)[1].getAttribute('draggable')).toBe('true');
  });
});
