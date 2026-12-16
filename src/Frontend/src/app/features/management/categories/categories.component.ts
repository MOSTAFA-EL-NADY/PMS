import { Component, Input, OnInit, signal, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { TranslocoDirective, TranslocoService } from '@jsverse/transloco';
import { CategoriesApi } from '../../../core/api/catalog.api';
import { AttributeDto, CategoryDto } from '../../../core/models/catalog.models';
import { DialogDirective } from '../../../shared/directives/dialog.directive';
import { DirtyGuard, UnsavedHintComponent } from '../../../shared/utils/dirty-guard';
import { FIELD_LENGTHS } from '../../../core/config/app-constants';
import { ErrorMessageService } from '../../../core/i18n/error-message.service';

@Component({
  selector: 'app-categories',
  standalone: true,
  imports: [FormsModule, TranslocoDirective, DialogDirective, UnsavedHintComponent],
  templateUrl: './categories.component.html',
  styleUrl: './categories.component.scss'
})
export class CategoriesComponent implements OnInit {
  private errors = inject(ErrorMessageService);
  private transloco = inject(TranslocoService);

  @Input() embedded = false;
  @Input() showHeader = true;

  readonly lengths = FIELD_LENGTHS;

  categories = signal<CategoryDto[]>([]);
  /** True once the first load answered, so "No categories yet" never shows while loading or after a failure. */
  loaded = signal(false);
  loadError = signal<string | null>(null);
  savingCategory = signal(false);
  savingAttribute = signal(false);

  /** Attribute waiting for the user to confirm its removal. */
  pendingAttributeRemoval = signal<AttributeDto | null>(null);
  removingAttribute = signal(false);
  removeAttributeError = signal<string | null>(null);

  showAddCategoryModal = false;
  newCategoryName = '';
  categoryError = '';
  /** Keeps the add-category dialog open on an outside click / Escape once a name was typed. */
  readonly categoryGuard = new DirtyGuard(() => this.newCategoryName);

  selectedCategoryName = '';
  attributeKey = '';
  attributeLabel = '';
  attributeError = '';

  constructor(private api: CategoriesApi) {}

  ngOnInit(): void {
    this.reload();
  }

  reload(selectName?: string) {
    this.loadError.set(null);
    this.api.list().subscribe({
      next: cats => {
        this.loaded.set(true);
        this.categories.set(cats);
        const target = selectName ?? this.selectedCategoryName;
        this.selectedCategoryName = cats.find(c => c.name === target)?.name ?? cats[0]?.name ?? '';
      },
      error: e => { this.categories.set([]); this.loadError.set(this.errors.message(e)); },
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
    this.categoryGuard.mark();
  }

  dismissAddCategory() { this.categoryGuard.dismiss(() => this.closeAddCategory()); }

  closeAddCategory() {
    this.showAddCategoryModal = false;
    this.newCategoryName = '';
    this.categoryError = '';
  }

  addCategory() {
    if (this.savingCategory()) return;
    this.categoryError = '';
    const name = this.newCategoryName.trim();
    if (!name) { this.categoryError = this.transloco.translate('categories.nameRequired'); return; }
    this.savingCategory.set(true);
    this.api.create(name).subscribe({
      next: () => { this.savingCategory.set(false); this.reload(name); this.closeAddCategory(); },
      error: e => { this.savingCategory.set(false); this.categoryError = this.errors.message(e); },
    });
  }

  addAttribute() {
    if (this.savingAttribute() || !this.attributeKey || !this.attributeLabel) return;
    this.attributeError = '';
    const category = this.selectedCategory;
    if (!category) return;
    this.savingAttribute.set(true);
    this.api.addAttribute(category.id, this.attributeKey, this.attributeLabel).subscribe({
      next: () => { this.savingAttribute.set(false); this.attributeKey = ''; this.attributeLabel = ''; this.reload(); },
      error: e => { this.savingAttribute.set(false); this.attributeError = this.errors.message(e); },
    });
  }

  askRemoveAttribute(attribute: AttributeDto) {
    this.removeAttributeError.set(null);
    this.pendingAttributeRemoval.set(attribute);
  }

  cancelRemoveAttribute() {
    this.pendingAttributeRemoval.set(null);
    this.removeAttributeError.set(null);
  }

  removeAttribute(key: string) {
    const category = this.selectedCategory;
    if (!category || this.removingAttribute()) return;
    this.removingAttribute.set(true);
    this.removeAttributeError.set(null);
    this.api.removeAttribute(category.id, key).subscribe({
      next: () => { this.removingAttribute.set(false); this.pendingAttributeRemoval.set(null); this.reload(); },
      // Kept open with the reason, instead of silently doing nothing.
      error: e => { this.removingAttribute.set(false); this.removeAttributeError.set(this.errors.message(e)); },
    });
  }
}
