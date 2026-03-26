import { Component, Input } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { StaticDataService, ProductCategory } from '../../../core/services/static-data.service';

@Component({
  selector: 'app-categories',
  standalone: true,
  imports: [FormsModule],
  templateUrl: './categories.component.html',
  styleUrl: './categories.component.scss'
})
export class CategoriesComponent {
  @Input() embedded = false;
  @Input() showHeader = true;

  showAddCategoryModal = false;
  newCategoryName = '';
  categoryError = '';

  selectedCategoryName = '';
  attributeKey = '';
  attributeLabel = '';
  attributeError = '';

  constructor(public data: StaticDataService) {
    this.selectedCategoryName = this.data.productCategories[0]?.name ?? '';
  }

  get selectedCategory(): ProductCategory | undefined {
    return this.data.getCategory(this.selectedCategoryName);
  }

  selectCategory(name: string) {
    this.selectedCategoryName = name;
    this.attributeKey = '';
    this.attributeLabel = '';
    this.attributeError = '';
  }

  openAddCategory() {
    this.newCategoryName = '';
    this.categoryError = '';
    this.showAddCategoryModal = true;
  }

  closeAddCategory() {
    this.showAddCategoryModal = false;
    this.newCategoryName = '';
    this.categoryError = '';
  }

  addCategory() {
    this.categoryError = '';
    try {
      const created = this.data.addCategory(this.newCategoryName);
      this.selectCategory(created.name);
      this.closeAddCategory();
    } catch (e: any) {
      this.categoryError = e?.message ?? 'Unable to create category.';
    }
  }

  addAttribute() {
    this.attributeError = '';
    if (!this.selectedCategoryName) return;

    try {
      this.data.addAttribute(this.selectedCategoryName, this.attributeKey, this.attributeLabel);
      this.attributeKey = '';
      this.attributeLabel = '';
    } catch (e: any) {
      this.attributeError = e?.message ?? 'Unable to add attribute.';
    }
  }

  removeAttribute(key: string) {
    if (!this.selectedCategoryName) return;
    this.data.removeAttribute(this.selectedCategoryName, key);
  }
}

