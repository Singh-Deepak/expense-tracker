import { Injectable } from '@angular/core';
import { saveFile } from '../../shared/utils/file-download';

// A thin injectable wrapper around the browser download, so components can be tested without real downloads.
@Injectable({ providedIn: 'root' })
export class FileSaver {
  save(blob: Blob, fileName: string): void {
    saveFile(blob, fileName);
  }
}
