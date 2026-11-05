import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { environment } from '../../../environments/environment';
import { PagedResult } from '../../core/models/common.models';
import { toParams } from '../../core/services/http-params';
import {
  CategoryDto, CountResult, CreateMovementBody, LocationDto, LowStockDto, MaterialDetail, MaterialDto, SaveLocationBody,
  SaveMaterialBody, StockBalanceDto, StockCountBody, StockMovementDto, UnitDto, UpdateMaterialBody,
} from './inventory.models';

@Injectable({ providedIn: 'root' })
export class InventoryApi {
  private readonly http = inject(HttpClient);
  private readonly root = environment.apiBaseUrl;

  // ---------- units, categories, stores ----------
  units(includeInactive = false) {
    return this.http.get<UnitDto[]>(`${this.root}/units`, { params: toParams({ includeInactive }) });
  }
  createUnit(body: { code: string; name: string; decimalPlaces: number }) { return this.http.post<UnitDto>(`${this.root}/units`, body); }
  deactivateUnit(id: number) { return this.http.post<void>(`${this.root}/units/${id}/deactivate`, {}); }
  activateUnit(id: number) { return this.http.post<void>(`${this.root}/units/${id}/activate`, {}); }

  categories(includeInactive = false) {
    return this.http.get<CategoryDto[]>(`${this.root}/material-categories`, { params: toParams({ includeInactive }) });
  }
  createCategory(name: string) { return this.http.post<CategoryDto>(`${this.root}/material-categories`, { name }); }
  renameCategory(id: number, name: string) { return this.http.put<CategoryDto>(`${this.root}/material-categories/${id}`, { name }); }
  deactivateCategory(id: number) { return this.http.post<void>(`${this.root}/material-categories/${id}/deactivate`, {}); }
  activateCategory(id: number) { return this.http.post<void>(`${this.root}/material-categories/${id}/activate`, {}); }

  locations(includeInactive = false) {
    return this.http.get<LocationDto[]>(`${this.root}/inventory-locations`, { params: toParams({ includeInactive }) });
  }
  createLocation(body: SaveLocationBody) { return this.http.post<LocationDto>(`${this.root}/inventory-locations`, body); }
  updateLocation(id: number, body: SaveLocationBody) { return this.http.put<LocationDto>(`${this.root}/inventory-locations/${id}`, body); }
  deactivateLocation(id: number) { return this.http.post<void>(`${this.root}/inventory-locations/${id}/deactivate`, {}); }
  activateLocation(id: number) { return this.http.post<void>(`${this.root}/inventory-locations/${id}/activate`, {}); }

  // ---------- materials ----------
  materials(q: {
    page?: number; pageSize?: number; search?: string; categoryId?: number | null; isActive?: boolean;
    lowStockOnly?: boolean; sortBy?: string; sortDir?: string;
  }) {
    return this.http.get<PagedResult<MaterialDto>>(`${this.root}/materials`, { params: toParams(q) });
  }
  material(id: number) { return this.http.get<MaterialDetail>(`${this.root}/materials/${id}`); }
  lowStock() { return this.http.get<LowStockDto[]>(`${this.root}/materials/low-stock`); }
  createMaterial(body: SaveMaterialBody) { return this.http.post<MaterialDetail>(`${this.root}/materials`, body); }
  updateMaterial(id: number, body: UpdateMaterialBody) { return this.http.put<MaterialDetail>(`${this.root}/materials/${id}`, body); }
  deactivateMaterial(id: number) { return this.http.post<void>(`${this.root}/materials/${id}/deactivate`, {}); }
  activateMaterial(id: number) { return this.http.post<void>(`${this.root}/materials/${id}/activate`, {}); }

  // ---------- stock ----------
  balances(q: { page?: number; pageSize?: number; search?: string; materialId?: number | null; locationId?: number | null; sortBy?: string; sortDir?: string }) {
    return this.http.get<PagedResult<StockBalanceDto>>(`${this.root}/stock-balances`, { params: toParams(q) });
  }
  movements(q: {
    page?: number; pageSize?: number; search?: string; materialId?: number | null; locationId?: number | null;
    type?: string; from?: string; to?: string; sortBy?: string; sortDir?: string;
  }) {
    return this.http.get<PagedResult<StockMovementDto>>(`${this.root}/stock-movements`, { params: toParams(q) });
  }
  postMovement(body: CreateMovementBody) { return this.http.post<StockMovementDto>(`${this.root}/stock-movements`, body); }
  reverse(id: number, reason: string) { return this.http.post<StockMovementDto>(`${this.root}/stock-movements/${id}/reverse`, { reason }); }
  count(body: StockCountBody) { return this.http.post<CountResult>(`${this.root}/stock-counts`, body); }
}