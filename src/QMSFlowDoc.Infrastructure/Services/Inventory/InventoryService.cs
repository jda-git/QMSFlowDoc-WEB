using Microsoft.EntityFrameworkCore;
using QMSFlowDoc.Application.Services.Inventory;
using QMSFlowDoc.Domain.Entities;
using QMSFlowDoc.Infrastructure.Persistence;
using QMSFlowDoc.Shared.DTOs;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace QMSFlowDoc.Infrastructure.Services.Inventory;

public class InventoryService : IInventoryService
{
    private readonly QmsDbContext _context;

    public InventoryService(QmsDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<ReagentListDto>> GetReagentsAsync(bool? isActive = null, bool? isLowStock = null)
    {
        var query = _context.Reagents
            .Include(r => r.Supplier)
            .Include(r => r.Lots)
            .AsQueryable();

        if (isActive.HasValue)
        {
            query = isActive.Value
                ? query.Where(r => r.Status == ReagentStatus.ACTIVO)
                : query.Where(r => r.Status != ReagentStatus.ACTIVO);
        }

        var list = await query.OrderBy(r => r.Name)
            .Select(r => new
            {
                r.Id,
                r.Name,
                r.Manufacturer,
                r.Reference,
                r.ReagentType,
                r.Classification,
                r.Status,
                SupplierName = r.Supplier != null ? r.Supplier.Name : null,
                r.MinStock,
                r.TargetStock,
                r.ReorderQty,
                r.Fluorescence,
                r.InternalCode,
                r.DefaultLocationId,
                Lots = r.Lots.Select(l => new
                {
                    l.Id,
                    l.LotNumber,
                    l.ExpiryDate,
                    l.AvailableQty,
                    l.Status
                }).ToList()
            })
            .ToListAsync();

        var dtos = list.Select(r =>
        {
            var activeLots = r.Lots.Where(l => l.AvailableQty > 0 && l.Status != LotStatus.CONSUMED).ToList();
            var totalStock = activeLots.Sum(l => l.AvailableQty);
            var nearestExpiry = activeLots.Any() ? activeLots.Min(l => l.ExpiryDate) : (DateTime?)null;

            int expiryStatus = 0; // OK
            if (nearestExpiry.HasValue)
            {
                var days = (nearestExpiry.Value.Date - DateTime.UtcNow.Date).TotalDays;
                if (days < 0) expiryStatus = 2; // Expired
                else if (days < 60) expiryStatus = 1; // Warning
            }

            return new ReagentListDto
            {
                Id = r.Id,
                Name = r.Name,
                Manufacturer = r.Manufacturer,
                Reference = r.Reference,
                ReagentType = r.ReagentType,
                Classification = r.Classification,
                Status = (QMSFlowDoc.Shared.Models.ReagentStatus)r.Status,
                SupplierName = r.SupplierName,
                TotalStock = totalStock,
                MinStock = r.MinStock,
                TargetStock = r.TargetStock,
                ReorderQty = r.ReorderQty,
                Fluorescence = r.Fluorescence,
                InternalCode = r.InternalCode,
                DefaultLocationId = r.DefaultLocationId,
                NearestExpiry = nearestExpiry,
                ExpiryStatus = expiryStatus,
                AvailableLots = activeLots.Select(l => new LotSummaryDto
                {
                    Id = l.Id,
                    LotNumber = l.LotNumber,
                    ExpiryDate = l.ExpiryDate,
                    Qty = l.AvailableQty
                }).ToList()
            };
        });

        if (isLowStock == true)
        {
            dtos = dtos.Where(r => r.TotalStock < r.MinStock);
        }

        return dtos.ToList();
    }

    public async Task<Reagent?> GetReagentByIdAsync(Guid id)
    {
        return await _context.Reagents
            .Include(r => r.Supplier)
            .Include(r => r.DefaultLocation)
            .Include(r => r.Lots.OrderByDescending(l => l.CreatedAt))
            .FirstOrDefaultAsync(r => r.Id == id);
    }

    public async Task<Reagent?> CreateReagentAsync(CreateReagentRequest request)
    {
        var reagent = new Reagent
        {
            Id = Guid.NewGuid(),
            Name = request.Name,
            Manufacturer = request.Manufacturer,
            ReagentType = request.ReagentType,
            Reference = request.Reference,
            Classification = request.Classification,
            StorageConditions = request.StorageConditions,
            OpenShelfLifeDays = request.OpenShelfLifeDays,
            MinStock = request.MinStock,
            TargetStock = request.TargetStock,
            ReorderQty = request.ReorderQty,
            Status = ReagentStatus.ACTIVO,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            Fluorescence = request.Fluorescence ?? "",
            ManufacturerCode = request.ManufacturerCode,
            InternalCode = request.InternalCode,
            SupplierId = request.SupplierId,
            DefaultLocationId = request.DefaultLocationId
        };

        _context.Reagents.Add(reagent);
        await LogAuditAsync("CREATE", "Reagent", reagent.Id, $"Reactivo creado: {reagent.Name}", request.SupplierId, "Sistema");
        await _context.SaveChangesAsync();
        return reagent;
    }

    public async Task<bool> UpdateReagentAsync(Guid id, CreateReagentRequest request)
    {
        var r = await _context.Reagents.FindAsync(id);
        if (r == null) return false;

        r.Name = request.Name;
        r.Manufacturer = request.Manufacturer;
        r.ReagentType = request.ReagentType;
        r.Reference = request.Reference;
        r.Classification = request.Classification;
        r.StorageConditions = request.StorageConditions;
        r.OpenShelfLifeDays = request.OpenShelfLifeDays;
        r.MinStock = request.MinStock;
        r.TargetStock = request.TargetStock;
        r.ReorderQty = request.ReorderQty;
        r.Fluorescence = request.Fluorescence ?? "";
        r.ManufacturerCode = request.ManufacturerCode;
        r.InternalCode = request.InternalCode;
        r.SupplierId = request.SupplierId;
        r.DefaultLocationId = request.DefaultLocationId;
        r.UpdatedAt = DateTime.UtcNow;

        await LogAuditAsync("EDIT", "Reagent", r.Id, $"Reactivo actualizado: {r.Name}", null, "Sistema");
        return await _context.SaveChangesAsync() > 0;
    }

    public async Task<bool> UpdateReagentStatusAsync(Guid id, int status)
    {
        var r = await _context.Reagents.FindAsync(id);
        if (r == null) return false;

        var oldStatus = r.Status;
        r.Status = (ReagentStatus)status;
        r.UpdatedAt = DateTime.UtcNow;

        await LogAuditAsync("STATUS_CHANGE", "Reagent", r.Id, $"Estado cambiado de {oldStatus} a {r.Status}", null, "Sistema");
        return await _context.SaveChangesAsync() > 0;
    }

    public async Task<List<ReagentLot>?> RegisterLotAsync(RegisterLotRequest request)
    {
        var actor = RequireMovementActor(request.UserId);
        var reagent = await _context.Reagents.AsNoTracking()
            .Where(r => r.Id == request.ReagentId)
            .Select(r => new { r.DefaultLocationId })
            .SingleOrDefaultAsync();
        if (reagent is null) return null;

        // Check if there is an existing active lot with same LotNumber and ExpiryDate for this Reagent
        var existingLot = await _context.ReagentLots
            .FirstOrDefaultAsync(l => l.ReagentId == request.ReagentId 
                                   && l.LotNumber == request.LotNumber 
                                   && l.ExpiryDate == request.ExpiryDate);

        if (existingLot != null)
        {
            if (request.LocationId.HasValue && request.LocationId != existingLot.LocationId)
                throw new InventoryValidationException("El lote ya está registrado en otra ubicación o sin asignar. Seleccione «Por defecto» para conservar su ubicación registrada; no se trasladan las existencias con esta entrada.");

            existingLot.ReceivedQty += request.ReceivedQty;
            existingLot.AvailableQty += request.ReceivedQty;
            
            // If the lot was previously consumed, reactivate it in quarantine for validation
            if (existingLot.Status == LotStatus.CONSUMED)
            {
                existingLot.Status = LotStatus.QUARANTINE;
            }

            var movement = new InventoryMovement
            {
                Id = Guid.NewGuid(),
                ReagentId = request.ReagentId,
                ReagentLotId = existingLot.Id,
                UserId = actor,
                Qty = request.ReceivedQty,
                MovementType = InventoryMovementType.IN,
                Reason = $"Lote {request.LotNumber} adicionado (Fusión con lote existente)",
                MovedAt = DateTime.UtcNow
            };
            _context.InventoryMovements.Add(movement);

            await LogAuditAsync("REGISTER_LOT_ADDITION", "ReagentLot", existingLot.Id, $"Adición de stock a lote existente: {existingLot.LotNumber} (+{request.ReceivedQty} uds.)", actor, "Sistema");
            await _context.SaveChangesAsync();
        }
        else
        {
            var locationId = request.LocationId ?? reagent.DefaultLocationId;
            if (locationId.HasValue && !await _context.StorageLocations.AnyAsync(l => l.Id == locationId))
                throw new InventoryValidationException("La ubicación seleccionada ya no existe. Actualice Inventario y vuelva a seleccionarla.");

            var lot = new ReagentLot
            {
                Id = Guid.NewGuid(),
                ReagentId = request.ReagentId,
                LotNumber = request.LotNumber,
                ReceivedQty = request.ReceivedQty,
                AvailableQty = request.ReceivedQty,
                ExpiryDate = request.ExpiryDate,
                ReceivedDate = request.ReceivedDate,
                LocationId = locationId,
                Status = LotStatus.QUARANTINE,
                CreatedAt = DateTime.UtcNow,
                PanelId = request.PanelId
            };
            _context.ReagentLots.Add(lot);
 
            var movement = new InventoryMovement
            {
                Id = Guid.NewGuid(),
                ReagentId = request.ReagentId,
                ReagentLotId = lot.Id,
                UserId = actor,
                Qty = request.ReceivedQty,
                MovementType = InventoryMovementType.IN,
                Reason = $"Lote {request.LotNumber} registrado en cuarentena - pendiente de liberación",
                MovedAt = DateTime.UtcNow
            };
            _context.InventoryMovements.Add(movement);
 
            await LogAuditAsync("REGISTER_LOT", "ReagentLot", lot.Id,
                $"Lote registrado en cuarentena: {lot.LotNumber} para reactivo {request.ReagentId}. Ubicación: {locationId?.ToString() ?? "sin asignar"}.",
                actor, "Sistema");
            await _context.SaveChangesAsync();
        }

        return await _context.ReagentLots
            .Where(l => l.ReagentId == request.ReagentId)
            .OrderByDescending(l => l.CreatedAt)
            .ToListAsync();
    }

    public async Task<bool> AdjustStockAsync(AdjustStockRequest request)
    {
        var actor = RequireMovementActor(request.UserId);
        var lot = await _context.ReagentLots.FindAsync(request.ReagentLotId);
        if (lot == null) return false;
        var priorStatus = lot.Status;
        var isUse = request.Qty < 0 && request.MovementType == QMSFlowDoc.Shared.Models.InventoryMovementType.OUT;

        // Validaciones estrictas ISO 15189 para salidas de stock (consumo clínico)
        if (request.Qty < 0)
        {
            // Solo se aplican validaciones clínicas para consumos ordinarios (OUT)
            if (request.MovementType == QMSFlowDoc.Shared.Models.InventoryMovementType.OUT)
            {
                var consumableStatuses = new[] { LotStatus.RELEASED, LotStatus.IN_USE };
                if (!consumableStatuses.Contains(lot.Status))
                {
                    throw new InvalidOperationException($"No se permite el consumo del lote {lot.LotNumber} porque su estado es {lot.Status}. Debe estar Liberado o En Uso.");
                }

                if (lot.ExpiryDate < DateTime.UtcNow)
                {
                    throw new InvalidOperationException($"El lote {lot.LotNumber} está caducado (fecha de caducidad: {lot.ExpiryDate:dd/MM/yyyy}). No se puede utilizar en clínica.");
                }
            }

            if (Math.Abs(request.Qty) > lot.AvailableQty)
            {
                throw new InvalidOperationException($"Stock insuficiente en el lote {lot.LotNumber}. Disponible: {lot.AvailableQty}, Solicitado: {Math.Abs(request.Qty)}.");
            }
        }

        lot.AvailableQty += request.Qty;
        if (lot.AvailableQty <= 0)
        {
            lot.AvailableQty = 0;
            lot.Status = request.MovementType == QMSFlowDoc.Shared.Models.InventoryMovementType.WASTE 
                ? LotStatus.EXPIRED 
                : LotStatus.CONSUMED;
        }
        else if (isUse && lot.Status == LotStatus.RELEASED)
        {
            // Inventory counts vials. A consumption does not establish an opening date.
            lot.Status = LotStatus.IN_USE;
        }

        var movement = new InventoryMovement
        {
            Id = Guid.NewGuid(),
            ReagentId = lot.ReagentId,
            ReagentLotId = lot.Id,
            UserId = actor,
            Qty = request.Qty,
            MovementType = (InventoryMovementType)request.MovementType,
            Reason = request.Reason,
            MovedAt = DateTime.UtcNow,
            Notes = request.Notes
        };
        _context.InventoryMovements.Add(movement);

        var transition = priorStatus == lot.Status ? "" : $" Estado: {priorStatus} → {lot.Status}.";
        await LogAuditAsync("ADJUST_STOCK", "ReagentLot", lot.Id, $"Stock ajustado en {request.Qty} unidades ({request.MovementType}). Motivo: {request.Reason}.{transition}", actor, "Sistema");
        return await _context.SaveChangesAsync() > 0;
    }

    public async Task<bool> ReleaseLotAsync(ReleaseLotRequest request)
    {
        var actor = RequireMovementActor(request.UserId);
        var lot = await _context.ReagentLots.FindAsync(request.LotId);
        if (lot == null) return false;

        if (lot.Status != LotStatus.QUARANTINE)
        {
            throw new InvalidOperationException($"El lote {lot.LotNumber} no está en cuarentena (estado actual: {lot.Status}).");
        }

        lot.Status = LotStatus.RELEASED;
        lot.ReleaseByUserId = actor;
        lot.ReleaseAt = DateTime.UtcNow;

        var movement = new InventoryMovement
        {
            Id = Guid.NewGuid(),
            ReagentId = lot.ReagentId,
            ReagentLotId = lot.Id,
            UserId = actor,
            Qty = 0,
            MovementType = InventoryMovementType.ADJUST,
            Reason = $"Liberación de cuarentena. Criterios: {request.AcceptanceCriteria}",
            MovedAt = DateTime.UtcNow,
            Notes = request.Notes
        };
        _context.InventoryMovements.Add(movement);

        await LogAuditAsync("RELEASE_LOT", "ReagentLot", lot.Id, $"Lote {lot.LotNumber} liberado de cuarentena. Criterios: {request.AcceptanceCriteria}", actor, request.UserName);
        return await _context.SaveChangesAsync() > 0;
    }

    public async Task<bool> UpdateLotStatusAsync(Guid lotId, LotStatus newStatus, Guid? userId, string username)
    {
        var actor = RequireMovementActor(userId);
        var lot = await _context.ReagentLots.FindAsync(lotId);
        if (lot == null) return false;

        var oldStatus = lot.Status;
        lot.Status = newStatus;

        if (newStatus == LotStatus.QUARANTINE)
        {
            lot.ReleaseByUserId = null;
            lot.ReleaseAt = null;
        }

        var movement = new InventoryMovement
        {
            Id = Guid.NewGuid(),
            ReagentId = lot.ReagentId,
            ReagentLotId = lot.Id,
            UserId = actor,
            Qty = 0,
            MovementType = InventoryMovementType.ADJUST,
            Reason = $"Estado de lote cambiado de {oldStatus} a {newStatus}",
            MovedAt = DateTime.UtcNow
        };
        _context.InventoryMovements.Add(movement);

        await LogAuditAsync("LOT_STATUS_CHANGE", "ReagentLot", lot.Id, $"Estado de lote cambiado de {oldStatus} a {newStatus}", actor, username);
        return await _context.SaveChangesAsync() > 0;
    }

    public async Task<bool> DeleteReagentAsync(Guid id)
    {
        var r = await _context.Reagents.FindAsync(id);
        if (r == null) return false;

        r.IsDeleted = true;
        r.UpdatedAt = DateTime.UtcNow;

        await LogAuditAsync("DELETE", "Reagent", r.Id, $"Reactivo borrado de forma lógica: {r.Name}", null, "Sistema");
        return await _context.SaveChangesAsync() > 0;
    }

    public async Task<List<InventoryMovementDto>> GetMovementsAsync(
        DateTime? from, DateTime? to, InventoryMovementType? type, Guid? reagentId)
    {
        // A historical movement is not withdrawn when its reagent is archived.
        // This read-only ledger keeps archived reference metadata, not operational stock eligibility.
        var query = _context.InventoryMovements.IgnoreQueryFilters()
            .Include(m => m.Reagent)
            .Include(m => m.ReagentLot)
            .AsQueryable();

        if (from.HasValue)
            query = query.Where(m => m.MovedAt >= from.Value);
        if (to.HasValue)
            query = query.Where(m => m.MovedAt <= to.Value);
        if (type.HasValue)
            query = query.Where(m => m.MovementType == type.Value);
        if (reagentId.HasValue)
            query = query.Where(m => m.ReagentId == reagentId.Value);

        return await query
            .OrderByDescending(m => m.MovedAt)
            .Take(500)
            .Select(m => new InventoryMovementDto(
                m.Id,
                m.MovedAt,
                "Sistema", 
                m.Reagent != null ? m.Reagent.Name : "?",
                m.Reagent != null ? m.Reagent.Manufacturer : null,
                m.Reagent != null ? m.Reagent.Fluorescence : null,
                m.MovementType.ToString(),
                m.Qty,
                m.ReagentLot != null ? m.ReagentLot.LotNumber : null,
                m.ReagentLot != null ? m.ReagentLot.ExpiryDate : null,
                m.Reason ?? ""
            ))
            .ToListAsync();
    }

    public async Task<IEnumerable<StorageLocation>> GetStorageLocationsAsync()
    {
        return await _context.StorageLocations.AsNoTracking().OrderBy(l => l.Name).ToListAsync();
    }

    public async Task<IEnumerable<Supplier>> GetSuppliersAsync()
    {
        var suppliers=await _context.Suppliers.AsNoTracking().OrderBy(s=>s.Name).ToListAsync();
        var scopes=await _context.SupplierQualificationScopes.AsNoTracking().Include(s=>s.Assessments).ToListAsync();
        foreach(var supplier in suppliers)SupplierQualificationSummary.Apply(supplier,scopes,DateTime.Today);
        return suppliers;
    }

    public async Task<Supplier?> CreateSupplierAsync(Supplier supplier)
    {
        supplier.Name = supplier.Name.Trim();
        if (string.IsNullOrWhiteSpace(supplier.Name))
        {
            throw new InvalidOperationException("El nombre del proveedor es obligatorio.");
        }

        var duplicate = await _context.Suppliers
            .AnyAsync(s => !s.IsDeleted && s.Name.ToLower() == supplier.Name.ToLower());
        if (duplicate)
        {
            throw new InvalidOperationException($"Ya existe un proveedor activo con el nombre '{supplier.Name}'.");
        }

        supplier.Id = supplier.Id == Guid.Empty ? Guid.NewGuid() : supplier.Id;
        supplier.ContactName = NormalizeText(supplier.ContactName);
        supplier.Email = NormalizeText(supplier.Email);
        supplier.Phone = NormalizeText(supplier.Phone);
        supplier.Address = NormalizeText(supplier.Address);
        supplier.Notes = NormalizeText(supplier.Notes);
        supplier.CreatedAt = DateTime.UtcNow;
        supplier.UpdatedAt = DateTime.UtcNow;
        supplier.IsDeleted = false;
        supplier.QualityStatus = SupplierQualityStatus.PENDIENTE;
        supplier.LastEvaluationDate = null;
        supplier.NextEvaluationDate = null;

        _context.Suppliers.Add(supplier);
        await LogAuditAsync("CREATE", "Supplier", supplier.Id, $"Proveedor creado: {supplier.Name}", null, "Sistema");
        await _context.SaveChangesAsync();
        return supplier;
    }

    public async Task<bool> UpdateSupplierAsync(Supplier supplier)
    {
        supplier.Name = supplier.Name.Trim();
        if (string.IsNullOrWhiteSpace(supplier.Name))
        {
            throw new InvalidOperationException("El nombre del proveedor es obligatorio.");
        }

        var existing = await _context.Suppliers.FindAsync(supplier.Id);
        if (existing == null || existing.IsDeleted)
        {
            return false;
        }

        var duplicate = await _context.Suppliers
            .AnyAsync(s => !s.IsDeleted && s.Id != supplier.Id && s.Name.ToLower() == supplier.Name.ToLower());
        if (duplicate)
        {
            throw new InvalidOperationException($"Ya existe otro proveedor activo con el nombre '{supplier.Name}'.");
        }

        existing.Name = supplier.Name;
        existing.ContactName = NormalizeText(supplier.ContactName);
        existing.Email = NormalizeText(supplier.Email);
        existing.Phone = NormalizeText(supplier.Phone);
        existing.Address = NormalizeText(supplier.Address);
        existing.Notes = NormalizeText(supplier.Notes);
        existing.Type = supplier.Type;
        existing.UpdatedAt = DateTime.UtcNow;

        await LogAuditAsync("EDIT", "Supplier", existing.Id, $"Proveedor actualizado: {existing.Name}", null, "Sistema");
        return await _context.SaveChangesAsync() > 0;
    }

    public async Task<bool> DeleteSupplierAsync(Guid id)
    {
        if(await _context.SupplierQualificationScopes.AnyAsync(s=>s.SupplierId==id))
            throw new InvalidOperationException("El proveedor tiene expediente de cualificación. Conserve su identidad y documente suspensión o retirada del alcance en Proveedores; no se oculta su historial.");
        var supplier = await _context.Suppliers.FindAsync(id);
        if (supplier == null || supplier.IsDeleted)
        {
            return false;
        }

        supplier.IsDeleted = true;
        supplier.UpdatedAt = DateTime.UtcNow;

        await LogAuditAsync("DELETE", "Supplier", supplier.Id, $"Proveedor borrado de forma lógica: {supplier.Name}", null, "Sistema");
        return await _context.SaveChangesAsync() > 0;
    }

    private static string? NormalizeText(string? value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static SupplierQualityStatus MapSupplierDecisionToQualityStatus(string? decision) => decision switch
    {
        "Aprobado" => SupplierQualityStatus.APTO,
        "Aprobado con restricciones" => SupplierQualityStatus.EN_OBSERVACION,
        "Reevaluar" => SupplierQualityStatus.EVALUACION_CADUCADA,
        "No aprobado" => SupplierQualityStatus.NO_APTO,
        _ => SupplierQualityStatus.PENDIENTE
    };

    public async Task<List<ActiveReagentDto>> GetActiveReagentsAsync(DateTime date)
    {
        var localStart = date.Date;
        var localEnd = localStart.AddDays(1).AddTicks(-1);
        var utcStart = localStart.ToUniversalTime();
        var utcEnd = localEnd.ToUniversalTime();

        var reagents = await _context.Reagents
            .Include(r => r.Supplier)
            .Include(r => r.Lots)
            .Where(r => !r.IsDeleted)
            .ToListAsync();

        var movements = await _context.InventoryMovements
            .Where(m => m.MovedAt <= utcEnd)
            .ToListAsync();

        var movementsByLot = movements
            .Where(m => m.ReagentLotId.HasValue)
            .GroupBy(m => m.ReagentLotId!.Value)
            .ToDictionary(g => g.Key, g => g.OrderBy(m => m.MovedAt).ToList());

        var result = new List<ActiveReagentDto>();

        foreach (var reagent in reagents)
        {
            var lotIds = reagent.Lots.Select(l => l.Id).ToHashSet();
            var reagentMovements = movements
                .Where(m => m.ReagentId == reagent.Id || (m.ReagentLotId.HasValue && lotIds.Contains(m.ReagentLotId.Value)))
                .ToList();

            var outMovements = reagentMovements
                .Where(m => m.MovementType == InventoryMovementType.OUT)
                .OrderByDescending(m => m.MovedAt)
                .ToList();

            if (!outMovements.Any())
            {
                // Si nunca consta que se hubiera consumido, poner "No disponible"
                result.Add(new ActiveReagentDto
                {
                    ReagentId = reagent.Id,
                    ReagentName = reagent.Name,
                    Manufacturer = reagent.Manufacturer,
                    InternalCode = reagent.InternalCode,
                    Fluorescence = reagent.Fluorescence,
                    ReagentType = reagent.ReagentType,
                    Reference = reagent.Reference,
                    Classification = reagent.Classification,
                    SupplierName = reagent.Supplier?.Name,
                    LotId = null,
                    LotNumber = "No disponible",
                    ExpiryDate = null,
                    AvailableQty = 0,
                    HistoricalQty = 0,
                    LastConsumedDate = null,
                    LastConsumedQty = 0
                });
                continue;
            }

            var dayOutMovements = outMovements
                .Where(m => m.MovedAt >= utcStart && m.MovedAt <= utcEnd)
                .ToList();

            var activeLotIds = new List<Guid>();

            if (dayOutMovements.Any())
            {
                // Si se usaron más de uno en el día, se muestran todos los involucrados
                activeLotIds = dayOutMovements
                    .Where(m => m.ReagentLotId.HasValue)
                    .Select(m => m.ReagentLotId!.Value)
                    .Distinct()
                    .ToList();
            }
            else
            {
                // Buscar el consumo más reciente antes del día
                var lastPriorOut = outMovements.FirstOrDefault(m => m.MovedAt < utcStart);
                if (lastPriorOut != null && lastPriorOut.ReagentLotId.HasValue)
                {
                    activeLotIds.Add(lastPriorOut.ReagentLotId.Value);
                }
            }

            if (!activeLotIds.Any())
            {
                // Si no hay consumos antes de esta fecha, reportar como no disponible
                result.Add(new ActiveReagentDto
                {
                    ReagentId = reagent.Id,
                    ReagentName = reagent.Name,
                    Manufacturer = reagent.Manufacturer,
                    InternalCode = reagent.InternalCode,
                    Fluorescence = reagent.Fluorescence,
                    ReagentType = reagent.ReagentType,
                    Reference = reagent.Reference,
                    Classification = reagent.Classification,
                    SupplierName = reagent.Supplier?.Name,
                    LotId = null,
                    LotNumber = "No disponible",
                    ExpiryDate = null,
                    AvailableQty = 0,
                    HistoricalQty = 0,
                    LastConsumedDate = null,
                    LastConsumedQty = 0
                });
                continue;
            }

            foreach (var lotId in activeLotIds)
            {
                var lot = reagent.Lots.FirstOrDefault(l => l.Id == lotId);
                if (lot == null) continue;

                decimal historicalQty = 0;
                if (movementsByLot.TryGetValue(lotId, out var lotMoves))
                {
                    historicalQty = lotMoves.Where(m => m.MovedAt <= utcEnd).Sum(m => m.Qty);
                }

                var lastLotOut = outMovements
                    .FirstOrDefault(m => m.ReagentLotId == lotId && m.MovedAt <= utcEnd);

                result.Add(new ActiveReagentDto
                {
                    ReagentId = reagent.Id,
                    ReagentName = reagent.Name,
                    Manufacturer = reagent.Manufacturer,
                    InternalCode = reagent.InternalCode,
                    Fluorescence = reagent.Fluorescence,
                    ReagentType = reagent.ReagentType,
                    Reference = reagent.Reference,
                    Classification = reagent.Classification,
                    SupplierName = reagent.Supplier?.Name,
                    LotId = lot.Id,
                    LotNumber = lot.LotNumber,
                    ExpiryDate = lot.ExpiryDate,
                    AvailableQty = lot.AvailableQty,
                    HistoricalQty = historicalQty,
                    LastConsumedDate = lastLotOut?.MovedAt,
                    LastConsumedQty = lastLotOut != null ? Math.Abs(lastLotOut.Qty) : 0
                });
            }
        }

        return result.OrderBy(r => r.InternalCode ?? r.ReagentName).ToList();
    }

    private static Guid RequireMovementActor(Guid? id) => id is { } actor && actor != Guid.Empty
        ? actor : throw new InventoryValidationException("No se pudo identificar al usuario del movimiento. Vuelva a iniciar sesión.");

    private Task LogAuditAsync(string action, string entityType, Guid? entityId, string details, Guid? userId, string username)
    {
        var audit = new AuditLog
        {
            Id = Guid.NewGuid(),
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Details = details,
            UserId = userId ?? Guid.Empty,
            UserName = username ?? "Sistema",
            Timestamp = DateTime.UtcNow,
            MachineName = Environment.MachineName,
            Result = "Success"
        };
        _context.AuditLogs.Add(audit);
        return Task.CompletedTask;
    }
}
