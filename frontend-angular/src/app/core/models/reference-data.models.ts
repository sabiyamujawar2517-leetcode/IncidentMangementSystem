// Mirrors CategoryDto and ServiceDto in the Catalog service (backend/Services/Catalog/.../Endpoints/CatalogEndpoints.cs).

export interface Category {
  id: string;
  name: string;
  description: string | null;
}

export interface ApplicationService {
  id: string;
  name: string;
  description: string | null;
  ownerTeam: string | null;
}
