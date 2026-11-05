export type MovementType = 'Receipt' | 'Issue' | 'Transfer' | 'Return' | 'Adjustment' | 'StockCount' | 'Reversal';
export type LocationType = 'Warehouse' | 'ProjectSite';

export interface UnitDto {
  id: number;
  code: string;
  name: string;
  decimalPlaces: number;
  isActive: boolean;
}

export interface CategoryDto {
  id: number;
  name: string;
  isActive: boolean;
  materialCount: number;
}

export interface LocationDto {
  id: number;
  name: string;
  locationType: LocationType;
  projectId: number | null;
  projectCode: string | null;
  projectName: string | null;
  isActive: boolean;
  stockLines: number;
}

export interface SaveLocationBody {
  name: string;
  locationType: LocationType;
  projectId: number | null;
}

export interface MaterialDto {
  id: number;
  materialCode: string;
  name: string;
  categoryId: number;
  categoryName: string;
  unitId: number;
  unitCode: string;
  unitDecimals: number;
  standardUnitCost: number;
  minimumStock: number;
  description: string | null;
  isActive: boolean;
  totalStock: number;
  isLowStock: boolean;
  hasMovements: boolean;
  rowVersion: string;
}

export interface StockLevelDto {
  locationId: number;
  locationName: string;
  locationType: LocationType;
  projectCode: string | null;
  quantity: number;
}

export interface MaterialDetail {
  material: MaterialDto;
  stock: StockLevelDto[];
}

export interface LowStockDto {
  materialId: number;
  materialCode: string;
  materialName: string;
  unitCode: string;
  minimumStock: number;
  totalStock: number;
  shortfall: number;
}

export interface SaveMaterialBody {
  name: string;
  categoryId: number;
  unitId: number;
  standardUnitCost: number;
  minimumStock: number;
  description: string | null;
}

export interface UpdateMaterialBody extends SaveMaterialBody {
  rowVersion: string;
}

export interface StockBalanceDto {
  materialId: number;
  materialCode: string;
  materialName: string;
  categoryName: string;
  unitCode: string;
  locationId: number;
  locationName: string;
  locationType: LocationType;
  projectCode: string | null;
  quantity: number;
  minimumStock: number;
}

export interface StockMovementDto {
  id: number;
  materialId: number;
  materialCode: string;
  materialName: string;
  unitCode: string;
  movementType: MovementType;
  quantity: number;
  sourceLocationId: number | null;
  sourceLocationName: string | null;
  destinationLocationId: number | null;
  destinationLocationName: string | null;
  projectId: number | null;
  projectCode: string | null;
  transactionDate: string;
  postedAt: string;
  reference: string | null;
  reason: string | null;
  countedQuantity: number | null;
  systemQuantity: number | null;
  reversesMovementId: number | null;
  isReversed: boolean;
  postedByName: string | null;
  canReverse: boolean;
}

export interface CreateMovementBody {
  movementType: MovementType;
  materialId: number;
  projectId: number | null;
  sourceLocationId: number | null;
  destinationLocationId: number | null;
  quantity: number;
  transactionDate: string;
  reference: string | null;
  reason: string | null;
  idempotencyKey: string;
}

export interface StockCountBody {
  materialId: number;
  locationId: number;
  countedQuantity: number;
  reason: string | null;
  idempotencyKey: string;
}

export interface CountResult {
  noDifference: boolean;
  systemQuantity: number;
  countedQuantity: number;
  movement: StockMovementDto | null;
}