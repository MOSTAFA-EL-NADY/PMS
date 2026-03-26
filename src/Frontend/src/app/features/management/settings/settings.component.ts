import { Component } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { CategoriesComponent } from '../categories/categories.component';

@Component({ selector:'app-settings', standalone:true, imports:[FormsModule, CategoriesComponent], templateUrl:'./settings.component.html', styleUrl:'./settings.component.scss' })
export class SettingsComponent {
  activeSection = 'general';
  sections = [
    { id:'general',      label:'General',          icon:'settings' },
    { id:'stores',       label:'Stores',            icon:'store' },
    { id:'payments',     label:'Payment Methods',   icon:'card' },
    { id:'taxes',        label:'Tax Settings',      icon:'tax' },
    { id:'categories',  label:'Categories & Attributes', icon:'categories' },
    { id:'receipts',     label:'Receipts',          icon:'receipt' },
    { id:'integrations', label:'Integrations',      icon:'connect' },
    { id:'security',     label:'Security',          icon:'lock' },
  ];
  storeName = 'Downtown Store';
  taxRate    = 8;
  currency   = 'USD';
  timezone   = 'America/New_York';

  getActiveSectionLabel(): string {
    return this.sections.find(s => s.id === this.activeSection)?.label ?? '';
  }
}
