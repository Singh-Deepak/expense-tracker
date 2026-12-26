import { Component, inject } from '@angular/core';
import { CategoryService } from '../../core/services/category.service';
import { CategoryManager } from './category-manager/category-manager';

@Component({
  selector: 'app-categories',
  imports: [CategoryManager],
  templateUrl: './categories.html',
})
export class Categories {
  constructor() {
    // Always refresh on entering the page so the expense counts are current.
    inject(CategoryService).reload();
  }
}
