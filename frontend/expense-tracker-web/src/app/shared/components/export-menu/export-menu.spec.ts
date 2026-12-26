import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { ExpenseService } from '../../../core/services/expense.service';
import { FileSaver } from '../../../core/services/file-saver';
import { ToastService } from '../../../core/services/toast.service';
import { ExportMenu } from './export-menu';

describe('ExportMenu', () => {
  const file = { blob: new Blob(['x']), fileName: 'expenses-20260315.xlsx' };
  let exportFn: ReturnType<typeof vi.fn>;
  let toasts: { success: ReturnType<typeof vi.fn>; error: ReturnType<typeof vi.fn> };
  let saver: { save: ReturnType<typeof vi.fn> };

  function setup(result = of(file)) {
    exportFn = vi.fn().mockReturnValue(result);
    toasts = { success: vi.fn(), error: vi.fn() };
    saver = { save: vi.fn() };
    TestBed.configureTestingModule({
      providers: [
        { provide: ExpenseService, useValue: { export: exportFn } },
        { provide: ToastService, useValue: toasts },
        { provide: FileSaver, useValue: saver },
      ],
    });
    const fixture = TestBed.createComponent(ExportMenu);
    fixture.componentRef.setInput('filter', { search: 'rent' });
    return fixture;
  }

  const toggle = (el: HTMLElement) => el.querySelector<HTMLButtonElement>('button.dropdown-toggle')!;
  const items = (el: HTMLElement) => Array.from(el.querySelectorAll<HTMLButtonElement>('.dropdown-item'));

  it('opens a menu with the two formats, and closes it on Escape', async () => {
    const fixture = setup();
    const el = fixture.nativeElement as HTMLElement;
    await fixture.whenStable();
    expect(items(el)).toHaveLength(0);

    toggle(el).click();
    await fixture.whenStable();
    expect(items(el).map((i) => i.textContent?.trim())).toEqual(['Excel (.xlsx)', 'CSV (.csv)']);

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    await fixture.whenStable();
    expect(items(el)).toHaveLength(0);
  });

  it('closes the menu when the user clicks elsewhere', async () => {
    const fixture = setup();
    const el = fixture.nativeElement as HTMLElement;
    toggle(el).click();
    await fixture.whenStable();

    document.body.click();
    await fixture.whenStable();

    expect(items(el)).toHaveLength(0);
  });

  it('exports with the current filter, saves the file and confirms with a toast', async () => {
    const fixture = setup();
    const el = fixture.nativeElement as HTMLElement;
    toggle(el).click();
    await fixture.whenStable();

    items(el)[0].click();
    await fixture.whenStable();

    expect(exportFn).toHaveBeenCalledWith({ search: 'rent' }, 'xlsx');
    expect(saver.save).toHaveBeenCalledWith(file.blob, file.fileName);
    expect(toasts.success).toHaveBeenCalledWith('Exported to expenses-20260315.xlsx.');
    expect(toggle(el).disabled).toBe(false);
  });

  it('requests csv from the second item', async () => {
    const fixture = setup();
    const el = fixture.nativeElement as HTMLElement;
    toggle(el).click();
    await fixture.whenStable();

    items(el)[1].click();

    expect(exportFn).toHaveBeenCalledWith({ search: 'rent' }, 'csv');
  });

  it('shows an error toast and does not save anything when the export fails', async () => {
    const fixture = setup(throwError(() => new Error('boom')));
    const el = fixture.nativeElement as HTMLElement;
    toggle(el).click();
    await fixture.whenStable();

    items(el)[0].click();
    await fixture.whenStable();

    expect(saver.save).not.toHaveBeenCalled();
    expect(toasts.error).toHaveBeenCalledWith('Something went wrong. Please try again.');
    expect(toggle(el).disabled).toBe(false);
  });
});
