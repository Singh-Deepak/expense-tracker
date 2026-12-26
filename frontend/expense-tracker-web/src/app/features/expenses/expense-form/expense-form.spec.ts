import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentRef } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { environment } from '../../../../environments/environment';
import { CategoryService } from '../../../core/services/category.service';
import { ExpenseForm } from './expense-form';

const categories = [
  { id: 1, name: 'Food', sortOrder: 0, expenseCount: 0 },
  { id: 2, name: 'Rent', sortOrder: 1, expenseCount: 0 },
];

describe('ExpenseForm', () => {
  let http: HttpTestingController;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ExpenseForm],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();
    http = TestBed.inject(HttpTestingController);
  });

  async function render(id?: string) {
    const fixture = TestBed.createComponent(ExpenseForm);
    if (id) (fixture.componentRef as ComponentRef<ExpenseForm>).setInput('id', id);
    await fixture.whenStable();
    http.expectOne(`${environment.apiUrl}/categories`).flush(categories);
    await fixture.whenStable();
    return { fixture, el: fixture.nativeElement as HTMLElement };
  }

  const type = (el: HTMLElement, selector: string, value: string, event = 'input') => {
    const control = el.querySelector<HTMLInputElement | HTMLSelectElement>(selector)!;
    control.value = value;
    control.dispatchEvent(new Event(event));
  };

  it('shows required-field messages and sends nothing when submitted empty', async () => {
    const { fixture, el } = await render();

    el.querySelector<HTMLButtonElement>('button[type=submit]')!.click();
    await fixture.whenStable();

    expect(el.textContent).toContain('This field is required.');
    http.expectNone(`${environment.apiUrl}/expenses`);
  });

  it('rejects an amount with too many decimals', async () => {
    const { fixture, el } = await render();

    type(el, '#amount', '10.999');
    el.querySelector<HTMLInputElement>('#amount')!.dispatchEvent(new Event('blur'));
    await fixture.whenStable();

    expect(el.textContent).toContain('Use at most 2 decimal places.');
  });

  it('posts a trimmed request and returns to the list', async () => {
    const { fixture, el } = await render();
    const navigate = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    type(el, '#title', '  Lunch  ');
    type(el, '#amount', '12.5');
    await fixture.whenStable();
    const category = el.querySelector<HTMLSelectElement>('#categoryId')!;
    category.selectedIndex = 1; // index 0 is the disabled placeholder
    category.dispatchEvent(new Event('change'));
    el.querySelector<HTMLButtonElement>('button[type=submit]')!.click();
    await fixture.whenStable();

    const req = http.expectOne(`${environment.apiUrl}/expenses`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toMatchObject({ title: 'Lunch', amount: 12.5, paymentMethod: 'Cash', description: null, notes: null });
    req.flush({});
    await fixture.whenStable();
    expect(navigate).toHaveBeenCalledWith(['/expenses']);
  });

  it('loads the expense in edit mode and saves with PUT', async () => {
    const fixture = TestBed.createComponent(ExpenseForm);
    (fixture.componentRef as ComponentRef<ExpenseForm>).setInput('id', 'abc');
    await fixture.whenStable();
    http.expectOne(`${environment.apiUrl}/categories`).flush(categories);
    http.expectOne(`${environment.apiUrl}/expenses/abc`).flush({
      expenseId: 'abc', title: 'Old title', description: 'd', amount: 20, categoryId: 1, categoryName: 'Food',
      expenseDate: '2026-02-01', paymentMethod: 'Upi', notes: null, createdAt: '', updatedAt: '',
    });
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);

    expect(el.querySelector<HTMLInputElement>('#title')!.value).toBe('Old title');
    expect(el.textContent).toContain('Edit expense');

    el.querySelector<HTMLButtonElement>('button[type=submit]')!.click();
    await fixture.whenStable();

    const req = http.expectOne(`${environment.apiUrl}/expenses/abc`);
    expect(req.request.method).toBe('PUT');
    expect(req.request.body).toMatchObject({ title: 'Old title', paymentMethod: 'Upi', expenseDate: '2026-02-01' });
    req.flush({});
  });

  // ---------- Category choices ----------

  const optionTexts = (el: HTMLElement) => [...el.querySelectorAll<HTMLOptionElement>('#categoryId option')].map((o) => o.textContent?.trim());

  it('offers the categories in the order the user arranged them', async () => {
    const { el } = await render();

    expect(optionTexts(el)).toEqual(['Choose a category', 'Food', 'Rent']);
  });

  it('opens the category manager from the form and closes it again', async () => {
    const { fixture, el } = await render();
    expect(el.querySelector('app-category-manager-dialog')).toBeNull();

    [...el.querySelectorAll<HTMLButtonElement>('button')].find((b) => b.textContent?.includes('Manage categories'))!.click();
    await fixture.whenStable();
    expect(el.querySelector('app-category-manager-dialog')).not.toBeNull();
    expect(el.querySelectorAll('app-category-manager-dialog li.list-group-item').length).toBe(2);

    el.querySelector<HTMLButtonElement>('.modal-footer .btn-primary')!.click();
    await fixture.whenStable();
    expect(el.querySelector('app-category-manager-dialog')).toBeNull();
  });

  it('adds a category from the dialog, lists it in the form and selects it', async () => {
    const { fixture, el } = await render();
    [...el.querySelectorAll<HTMLButtonElement>('button')].find((b) => b.textContent?.includes('Manage categories'))!.click();
    await fixture.whenStable();

    type(el, '#new-category-name', 'Pets');
    el.querySelector<HTMLButtonElement>('app-category-manager-dialog form button[type=submit]')!.click();
    await fixture.whenStable();
    http.expectOne(`${environment.apiUrl}/categories`).flush({ id: 9, name: 'Pets', sortOrder: 2, expenseCount: 0 });
    await fixture.whenStable();

    expect(optionTexts(el)).toEqual(['Choose a category', 'Food', 'Rent', 'Pets']);
    const select = el.querySelector<HTMLSelectElement>('#categoryId')!;
    expect(select.selectedOptions[0].textContent?.trim()).toBe('Pets');
  });

  it('clears the chosen category if it is deleted in the manager', async () => {
    const { fixture, el } = await render();
    const select = el.querySelector<HTMLSelectElement>('#categoryId')!;
    select.selectedIndex = 1; // Food
    select.dispatchEvent(new Event('change'));
    await fixture.whenStable();
    expect(select.selectedOptions[0].textContent?.trim()).toBe('Food');

    TestBed.inject(CategoryService).remove(1).subscribe();
    http.expectOne(`${environment.apiUrl}/categories/1`).flush(null);
    await fixture.whenStable();

    expect(optionTexts(el)).toEqual(['Choose a category', 'Rent']);
    expect(select.selectedOptions[0].textContent?.trim()).toBe('Choose a category');
  });

  it('keeps the category of the expense being edited while the list is still loading', async () => {
    const fixture = TestBed.createComponent(ExpenseForm);
    (fixture.componentRef as ComponentRef<ExpenseForm>).setInput('id', 'abc');
    await fixture.whenStable();
    // The expense arrives before the categories do.
    http.expectOne(`${environment.apiUrl}/expenses/abc`).flush({
      expenseId: 'abc', title: 'Old', description: null, amount: 20, categoryId: 2, categoryName: 'Rent',
      expenseDate: '2026-02-01', paymentMethod: 'Cash', notes: null, createdAt: '', updatedAt: '',
    });
    await fixture.whenStable();
    http.expectOne(`${environment.apiUrl}/categories`).flush(categories);
    await fixture.whenStable();

    const select = (fixture.nativeElement as HTMLElement).querySelector<HTMLSelectElement>('#categoryId')!;
    expect(select.selectedOptions[0].textContent?.trim()).toBe('Rent');
  });
});
