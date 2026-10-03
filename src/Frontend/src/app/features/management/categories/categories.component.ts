import { Component, Input, OnInit, signal, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { CategoriesApi } from '../../../core/api/catalog.api';
import { CategoryDto } from '../../../core/models/catalog.models';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';

@Component({
  selector: 'app-categories',
  standalone: true,
  imports: [FormsModule, TranslocoDirective],
  templateUrl: './categories.component.html',
  styleUrl: './categories.component.scss'
})
export class CategoriesComponent implements OnInit {
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);

  @Input() embedded = false;
  @Input() showHeader = true;

  categories = signal<CategoryDto[]>([]);

  showAddCategoryModal = false;
  newCategoryName = '';
  categoryError = '';

  selectedCategoryName = '';
  attributeKey = '';
  attributeLabel = '';
  attributeError = '';

  constructor(private api: CategoriesApi) {}

  ngOnInit(): void {
    this.reload();
  }

  reload(selectName?: string) {
    this.api.list().subscribe({
      next: cats => {
        this.categories.set(cats);
        const target = selectName ?? this.selectedCategoryName;
        this.selectedCategoryName = cats.find(c => c.name === target)?.name ?? cats[0]?.name ?? '';
      },
      error: () => this.categories.set([]),
    });
  }

  get selectedCategory(): CategoryDto | undefined {
    return this.categories().find(c => c.name === this.selectedCategoryName);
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
    const name = this.newCategoryName.trim();
    if (!name) { this.categoryError = this.transloco.translate('categories.nameRequired'); return; }
    this.api.create(name).subscribe({
      next: () => { this.reload(name); this.closeAddCategory(); },
      error: e => this.categoryError = this.errors.message(e),
    });
  }

  addAttribute() {
    this.attributeError = '';
    const category = this.selectedCategory;
    if (!category) return;
    this.api.addAttribute(category.id, this.attributeKey, this.attributeLabel).subscribe({
      next: () => { this.attributeKey = ''; this.attributeLabel = ''; this.reload(); },
      error: e => this.attributeError = this.errors.message(e),
    });
  }

  removeAttribute(key: string) {
    const category = this.selectedCategory;
    if (!category) return;
    this.api.removeAttribute(category.id, key).subscribe({ next: () => this.reload() });
  }
}
