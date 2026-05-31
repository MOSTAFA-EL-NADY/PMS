import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { ApiService } from './api.service';
import {
  CategoryDto,
  PagedResult,
  ProductListItem,
  SaveProductRequest,
} from '../models/catalog.models';

@Injectable({ providedIn: 'root' })
export class ProductsApi {
  private api = inject(ApiService);

  list(opts: { search?: string; category?: string; status?: string; page?: number; pageSize?: number } = {})
    : Observable<PagedResult<ProductListItem>> {
    return this.api.get<PagedResult<ProductListItem>>('product', {
      search: opts.search,
      category: opts.category,
      status: opts.status,
      page: opts.page ?? 1,
      pageSize: opts.pageSize ?? 100,
    });
  }

  create(request: SaveProductRequest): Observable<string> {
    return this.api.post<string>('product', request);
  }

  update(id: string, request: SaveProductRequest): Observable<boolean> {
    return this.api.put<boolean>(`product/${id}`, request);
  }

  remove(id: string): Observable<boolean> {
    return this.api.delete<boolean>(`product/${id}`);
  }
}

@Injectable({ providedIn: 'root' })
export class CategoriesApi {
  private api = inject(ApiService);

  list(): Observable<CategoryDto[]> {
    return this.api.get<CategoryDto[]>('category');
  }

  create(name: string): Observable<string> {
    return this.api.post<string>('category', { name });
  }

  remove(id: string): Observable<boolean> {
    return this.api.delete<boolean>(`category/${id}`);
  }

  addAttribute(categoryId: string, key: string, label: string): Observable<boolean> {
    return this.api.post<boolean>(`category/${categoryId}/attributes`, { key, label });
  }

  removeAttribute(categoryId: string, key: string): Observable<boolean> {
    return this.api.delete<boolean>(`category/${categoryId}/attributes/${encodeURIComponent(key)}`);
  }
}
