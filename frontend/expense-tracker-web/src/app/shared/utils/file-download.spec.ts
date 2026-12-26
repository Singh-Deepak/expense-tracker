import { fileNameFromDisposition, saveFile } from './file-download';

describe('fileNameFromDisposition', () => {
  it.each([
    ['attachment; filename=expenses-20260315.xlsx', 'expenses-20260315.xlsx'],
    ['attachment; filename="my expenses.csv"', 'my expenses.csv'],
    ["attachment; filename=plain.csv; filename*=UTF-8''caf%C3%A9.csv", 'café.csv'],
  ])('reads %s', (header, expected) => expect(fileNameFromDisposition(header, 'fallback')).toBe(expected));

  it('uses the fallback for a missing header or a broken encoding', () => {
    expect(fileNameFromDisposition(null, 'fallback.csv')).toBe('fallback.csv');
    expect(fileNameFromDisposition('attachment', 'fallback.csv')).toBe('fallback.csv');
    expect(fileNameFromDisposition("attachment; filename*=UTF-8''%E0%A4%A", 'fallback.csv')).toBe('fallback.csv');
  });
});

describe('saveFile', () => {
  afterEach(() => vi.restoreAllMocks());

  it('clicks a temporary download link with the right name, then releases the object URL', () => {
    vi.useFakeTimers();
    const create = vi.fn().mockReturnValue('blob:fake');
    const revoke = vi.fn();
    vi.stubGlobal('URL', { createObjectURL: create, revokeObjectURL: revoke });
    const click = vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(() => undefined);
    let downloadName = '';
    click.mockImplementation(function (this: HTMLAnchorElement) {
      downloadName = this.download;
    });

    saveFile(new Blob(['x']), 'expenses.csv');

    expect(click).toHaveBeenCalledTimes(1);
    expect(downloadName).toBe('expenses.csv');
    expect(revoke).not.toHaveBeenCalled();
    vi.advanceTimersByTime(10_000);
    expect(revoke).toHaveBeenCalledWith('blob:fake');

    vi.useRealTimers();
    vi.unstubAllGlobals();
  });
});
