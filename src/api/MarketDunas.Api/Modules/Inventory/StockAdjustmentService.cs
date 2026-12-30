using MarketDunas.Api.Infrastructure.Errors;
using MarketDunas.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace MarketDunas.Api.Modules.Inventory;

/// <summary>Conteos, mermas y correcciones: preparar, presentar, autorizar o rechazar (D11).</summary>
public sealed class StockAdjustmentService(MarketDunasDbContext db, TimeProvider clock)
{
    private const int MaxLines = 200;

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<Outcome<AdjustmentDetailResponse>> CreateAsync(AdjustmentCreateRequest request, int userId, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        if (request.ClientRequestId is not { } requestId || requestId == Guid.Empty)
        {
            errors["clientRequestId"] = "Es obligatorio.";
            requestId = Guid.Empty;
        }

        if (!StockAdjustment.Reasons.Contains(request.Reason))
        {
            errors["reason"] = "El motivo no existe.";
        }

        var (document, notes) = ReadHeader(request.Reason, request.DocumentReference, request.Notes, errors);
        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        if (await FindByRequestAsync(requestId, userId, cancellationToken) is { } previous)
        {
            return previous;
        }

        var adjustment = new StockAdjustment
        {
            Reason = request.Reason!,
            Status = StockAdjustment.Draft,
            DocumentReference = document,
            Notes = notes,
            RequestedByUserId = userId,
            CreatedAt = Now,
            ClientRequestId = requestId,
        };
        db.StockAdjustments.Add(adjustment);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.IsDuplicate(StockAdjustmentConfiguration.UniqueRequestIndex))
        {
            return await FindByRequestAsync(requestId, userId, cancellationToken) is { } first ? first : NotFound();
        }

        return await DetailAsync(adjustment.Id, userId, cancellationToken);
    }

    public async Task<Outcome<AdjustmentDetailResponse>> UpdateAsync(long id, AdjustmentUpdateRequest request, int userId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var (adjustment, problem) = await LockDraftAsync(id, userId, cancellationToken);
        if (adjustment is null)
        {
            return problem!;
        }

        var errors = new FieldErrors();
        var (document, notes) = ReadHeader(adjustment.Reason, request.DocumentReference, request.Notes, errors);
        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        if (request.Version != Convert.ToBase64String(adjustment.Version))
        {
            return Conflict("adjustment_changed", "La solicitud cambió después de abrirla. Vuelve a cargarla.");
        }

        adjustment.DocumentReference = document;
        adjustment.Notes = notes;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await DetailAsync(id, userId, cancellationToken);
    }

    /// <summary>Anota un producto. El saldo y el último movimiento se leen juntos, con la existencia bloqueada: son la base del conteo.</summary>
    public async Task<Outcome<AdjustmentDetailResponse>> SaveLineAsync(long id, int productId, AdjustmentLineRequest request, int userId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var (adjustment, problem) = await LockDraftAsync(id, userId, cancellationToken);
        if (adjustment is null)
        {
            return problem!;
        }

        var product = await db.Products.AsNoTracking().Include(candidate => candidate.Unit).SingleOrDefaultAsync(candidate => candidate.Id == productId, cancellationToken);
        if (product is null)
        {
            return ApiProblems.Create(StatusCodes.Status404NotFound, "product_not_found", "El producto no existe.");
        }

        var (field, text) = adjustment.Reason switch
        {
            StockAdjustment.InitialLoad or StockAdjustment.CountDifference => ("countedQuantity", request.CountedQuantity),
            StockAdjustment.Shrinkage or StockAdjustment.Damage => ("lostQuantity", request.LostQuantity),
            _ => ("correctQuantity", request.CorrectQuantity),
        };
        var errors = new FieldErrors();
        foreach (var (name, value) in new[] { ("countedQuantity", request.CountedQuantity), ("lostQuantity", request.LostQuantity), ("correctQuantity", request.CorrectQuantity) })
        {
            if (name != field && value is not null)
            {
                errors[name] = "No corresponde al motivo de la solicitud.";
            }
        }

        if (Quantity.Read(text, product.Unit!.AllowsFractions, out var quantity, allowZero: field != "lostQuantity") is { } invalid)
        {
            errors[field] = invalid;
        }

        var now = Now;
        var observedAt = request.ObservedAt?.UtcDateTime ?? now;
        if (observedAt > now)
        {
            errors["observedAt"] = "No puede ser posterior al momento actual.";
        }

        var isCorrection = adjustment.Reason == StockAdjustment.EntryError;
        if (isCorrection != request.CorrectedMovementId is not null)
        {
            errors["correctedMovementId"] = isCorrection ? "Elige el movimiento que se corrige." : "No corresponde al motivo de la solicitud.";
        }

        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        var stock = await db.LockStockAsync(productId, cancellationToken);
        var lastMovementId = await db.StockMovements.Where(movement => movement.ProductId == productId).MaxAsync(movement => (long?)movement.Id, cancellationToken);
        decimal corrected;
        decimal? correctMovement = null;
        if (adjustment.Reason == StockAdjustment.InitialLoad)
        {
            corrected = quantity;
            if (stock is not null)
            {
                return Rejected("already_loaded", AlreadyLoaded);
            }
        }
        else if (stock is not { } registered)
        {
            return Rejected("no_initial_load", NoInitialLoad);
        }
        else if (adjustment.Reason == StockAdjustment.CountDifference)
        {
            corrected = quantity;
        }
        else if (!isCorrection)
        {
            corrected = registered - quantity;
        }
        else
        {
            var original = await db.StockMovements.AsNoTracking().SingleOrDefaultAsync(movement => movement.Id == request.CorrectedMovementId && movement.ProductId == productId, cancellationToken);
            if (original is null)
            {
                errors["correctedMovementId"] = "El movimiento no existe o es de otro producto.";
                return Invalid(errors);
            }

            // Quien solicita escribe la cantidad sin signo: el sentido es el del movimiento original.
            correctMovement = original.Quantity < 0 ? -quantity : quantity;
            corrected = registered + correctMovement.Value - original.Quantity;
            if (corrected == registered)
            {
                errors["correctQuantity"] = "Es la misma cantidad que ya está registrada: no hay nada que corregir.";
                return Invalid(errors);
            }
        }

        var line = await db.StockAdjustmentLines.SingleOrDefaultAsync(candidate => candidate.StockAdjustmentId == id && candidate.ProductId == productId, cancellationToken);
        if (line is null)
        {
            if (await db.StockAdjustmentLines.CountAsync(candidate => candidate.StockAdjustmentId == id, cancellationToken) >= MaxLines)
            {
                return Rejected("too_many_lines", $"Cada solicitud admite hasta {MaxLines} productos. Presenta esta y continúa en otra.");
            }

            line = new StockAdjustmentLine { StockAdjustmentId = id, ProductId = productId, UnitCode = product.UnitCode };
            db.StockAdjustmentLines.Add(line);
        }

        line.UnitCode = product.UnitCode;
        line.RegisteredQuantity = stock;
        line.CorrectedQuantity = corrected;
        line.ObservedAt = observedAt;
        line.RecordedAt = now;
        line.LastMovementId = lastMovementId;
        line.CorrectedMovementId = request.CorrectedMovementId;
        line.CorrectMovementQuantity = correctMovement;

        // Una línea que ya no se podría aplicar no se guarda: se explica en el momento.
        if ((await FindProblemsAsync(adjustment, [line], cancellationToken)).TryGetValue(productId, out var found))
        {
            return Rejected(found.Code, found.Message);
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await DetailAsync(id, userId, cancellationToken);
    }

    public async Task<Outcome<AdjustmentDetailResponse>> RemoveLineAsync(long id, int productId, int userId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var (adjustment, problem) = await LockDraftAsync(id, userId, cancellationToken);
        if (adjustment is null)
        {
            return problem!;
        }

        await db.StockAdjustmentLines.Where(line => line.StockAdjustmentId == id && line.ProductId == productId).ExecuteDeleteAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await DetailAsync(id, userId, cancellationToken);
    }

    public async Task<Outcome<AdjustmentDetailResponse>> SubmitAsync(long id, int userId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var (adjustment, problem) = await LockDraftAsync(id, userId, cancellationToken);
        if (adjustment is null)
        {
            return problem!;
        }

        var lines = await LinesAsync(id, cancellationToken);
        if (lines.Count == 0)
        {
            return Rejected("empty_adjustment", "Agrega al menos un producto antes de presentar la solicitud.");
        }

        var problems = await FindProblemsAsync(adjustment, lines, cancellationToken);
        if (problems.Count > 0)
        {
            return NotApplicable(problems, StatusCodes.Status422UnprocessableEntity);
        }

        adjustment.Status = StockAdjustment.Pending;
        adjustment.RequestedAt = Now;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await DetailAsync(id, userId, cancellationToken);
    }

    public async Task<Outcome<AdjustmentDetailResponse>> DiscardAsync(long id, int userId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var (adjustment, problem) = await LockDraftAsync(id, userId, cancellationToken);
        if (adjustment is null)
        {
            return problem!;
        }

        adjustment.Status = StockAdjustment.Discarded;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await DetailAsync(id, userId, cancellationToken);
    }

    /// <summary>
    /// Autoriza y ejecuta: solicitud, existencias y movimientos se guardan juntos o no se guarda nada. El orden (solicitud,
    /// existencias, movimientos) lo exige <c>TR_StockMovement_Origin</c>.
    /// </summary>
    public async Task<Outcome<AdjustmentDetailResponse>> AuthorizeAsync(long id, AdjustmentDecisionRequest request, int userId, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var note = errors.Optional("note", request.Note, StockAdjustmentConfiguration.NoteLength);
        if (errors.Count > 0)
        {
            return Invalid(errors);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var (adjustment, problem) = await LockPendingAsync(id, userId, cancellationToken);
        if (adjustment is null)
        {
            return problem!;
        }

        var lines = await LinesAsync(id, cancellationToken);
        foreach (var line in lines)
        {
            await db.LockStockAsync(line.ProductId, cancellationToken);
        }

        var problems = await FindProblemsAsync(adjustment, lines, cancellationToken);
        if (problems.Count > 0)
        {
            return NotApplicable(problems, StatusCodes.Status409Conflict);
        }

        var now = Now;
        adjustment.Status = StockAdjustment.Executed;
        adjustment.DecidedByUserId = userId;
        adjustment.DecidedAt = now;
        adjustment.DecisionNote = note;
        adjustment.ExecutedAt = now;
        await db.SaveChangesAsync(cancellationToken);

        var isInitial = adjustment.Reason == StockAdjustment.InitialLoad;
        if (isInitial)
        {
            db.StockBalances.AddRange(lines.Select(line => new StockBalance { ProductId = line.ProductId, Quantity = line.CorrectedQuantity, UpdatedAt = now }));
            await db.SaveChangesAsync(cancellationToken);
        }

        foreach (var line in lines.Where(line => isInitial || line.Difference != 0))
        {
            db.StockMovements.Add(new StockMovement
            {
                ProductId = line.ProductId,
                Type = isInitial ? StockMovement.InitialLoad : StockMovement.Adjustment,
                Quantity = line.Difference,
                BalanceAfter = isInitial ? line.CorrectedQuantity : await db.AddStockAsync(line.ProductId, line.Difference, now, cancellationToken),
                StockAdjustmentLineId = line.Id,
                CorrectsMovementId = line.CorrectedMovementId,
                UserId = userId,
                OccurredAt = now,
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await DetailAsync(id, userId, cancellationToken);
    }

    /// <summary>Rechaza con una observación obligatoria. No lee ni cambia existencias, y no genera movimientos.</summary>
    public async Task<Outcome<AdjustmentDetailResponse>> RejectAsync(long id, AdjustmentDecisionRequest request, int userId, CancellationToken cancellationToken)
    {
        var errors = new FieldErrors();
        var note = errors.Required("note", request.Note, StockAdjustmentConfiguration.NoteLength);
        if (errors.Count > 0)
        {
            return errors.ToProblem("invalid_decision", "Explica por qué rechazas la solicitud.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var (adjustment, problem) = await LockPendingAsync(id, userId, cancellationToken);
        if (adjustment is null)
        {
            return problem!;
        }

        adjustment.Status = StockAdjustment.Rejected;
        adjustment.DecidedByUserId = userId;
        adjustment.DecidedAt = Now;
        adjustment.DecisionNote = note;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return await DetailAsync(id, userId, cancellationToken);
    }

    /// <summary>Los borradores y descartes solo los ve su autor.</summary>
    public IQueryable<StockAdjustment> Visible(int userId) => db.StockAdjustments.Where(adjustment =>
        adjustment.RequestedByUserId == userId || (adjustment.Status != StockAdjustment.Draft && adjustment.Status != StockAdjustment.Discarded));

    public Task<List<AdjustmentSummaryResponse>> SummariesAsync(IQueryable<StockAdjustment> query, CancellationToken cancellationToken) =>
        query.AsNoTracking().Select(adjustment => new AdjustmentSummaryResponse(
            adjustment.Id, adjustment.Reason, adjustment.Status, adjustment.DocumentReference, adjustment.Notes,
            adjustment.RequestedByUserId, adjustment.RequestedBy!.DisplayName, adjustment.CreatedAt, adjustment.RequestedAt,
            adjustment.DecidedBy!.DisplayName, adjustment.DecidedAt, adjustment.DecisionNote, adjustment.ExecutedAt,
            adjustment.Lines.Count, adjustment.Lines.Count(line => line.Difference != 0))).ToListAsync(cancellationToken);

    public async Task<Outcome<AdjustmentDetailResponse>> DetailAsync(long id, int userId, CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();
        var summary = (await SummariesAsync(Visible(userId).Where(adjustment => adjustment.Id == id), cancellationToken)).SingleOrDefault();
        if (summary is null)
        {
            return NotFound();
        }

        var adjustment = await db.StockAdjustments.AsNoTracking().SingleAsync(candidate => candidate.Id == id, cancellationToken);
        var lines = await db.StockAdjustmentLines.AsNoTracking().Where(line => line.StockAdjustmentId == id)
            .Include(line => line.Product!.Unit).Include(line => line.Movement).Include(line => line.CorrectedMovement!.StockAdjustmentLine!.StockAdjustment)
            .OrderBy(line => line.Product!.Name).ThenBy(line => line.ProductId).AsSplitQuery().ToListAsync(cancellationToken);
        var isOpen = StockAdjustment.Open.Contains(adjustment.Status);
        var problems = isOpen ? await FindProblemsAsync(adjustment, lines, cancellationToken) : [];
        var ids = lines.ConvertAll(line => line.ProductId);
        var stock = await db.StockBalances.AsNoTracking().Where(balance => ids.Contains(balance.ProductId))
            .ToDictionaryAsync(balance => balance.ProductId, balance => balance.Quantity, cancellationToken);
        return new AdjustmentDetailResponse(summary, Convert.ToBase64String(adjustment.Version), lines.ConvertAll(line => new AdjustmentLineResponse(
            line.ProductId, line.Product!.Code, line.Product.Name, line.Product.Unit!.Symbol,
            Format(line.RegisteredQuantity), Quantity.Format(line.CorrectedQuantity), Quantity.Format(line.Difference),
            isOpen && stock.TryGetValue(line.ProductId, out var current) ? Quantity.Format(current) : null,
            line.ObservedAt, line.RecordedAt,
            line.CorrectedMovement is { } original
                ? new AdjustmentCorrectionResponse(
                    original.Id, original.Type, original.StockAdjustmentLine?.StockAdjustment?.Reason, original.OccurredAt, Quantity.Format(original.Quantity), Quantity.Format(line.CorrectMovementQuantity!.Value))
                : null,
            line.Movement is { } movement
                ? new AdjustmentMovementResponse(movement.Id, Quantity.Format(movement.Quantity), Quantity.Format(movement.BalanceAfter - movement.Quantity), Quantity.Format(movement.BalanceAfter))
                : null,
            problems.TryGetValue(line.ProductId, out var problem) ? problem.Message : null)));
    }

    public async Task<List<StockDifferenceResponse>> DifferencesAsync(IQueryable<StockAdjustmentLine> query, CancellationToken cancellationToken)
    {
        var rows = await query.AsNoTracking().Select(line => new
        {
            line.StockAdjustmentId,
            line.StockAdjustment!.Reason,
            line.StockAdjustment.Status,
            line.ProductId,
            line.Product!.Code,
            line.Product.Name,
            line.Product.Unit!.Symbol,
            line.RegisteredQuantity,
            line.CorrectedQuantity,
            line.Difference,
            line.ObservedAt,
            RequestedBy = line.StockAdjustment.RequestedBy!.DisplayName,
            DecidedBy = line.StockAdjustment.DecidedBy!.DisplayName,
        }).ToListAsync(cancellationToken);
        return rows.ConvertAll(row => new StockDifferenceResponse(
            row.StockAdjustmentId, row.Reason, row.Status, row.ProductId, row.Code, row.Name, row.Symbol, Quantity.Format(row.RegisteredQuantity ?? 0),
            Quantity.Format(row.CorrectedQuantity), Quantity.Format(row.Difference), row.ObservedAt, row.RequestedBy, row.DecidedBy));
    }

    /// <summary>Compara cada existencia con la suma de sus movimientos y con el último saldo. Sin diferencias, la lista llega vacía.</summary>
    public async Task<StockReconciliationResponse> ReconcileAsync(CancellationToken cancellationToken)
    {
        var rows = await db.Products.AsNoTracking().Select(product => new
        {
            product.Id,
            product.Code,
            product.Name,
            Balance = db.StockBalances.Where(balance => balance.ProductId == product.Id).Select(balance => (decimal?)balance.Quantity).SingleOrDefault(),
            Total = db.StockMovements.Where(movement => movement.ProductId == product.Id).Sum(movement => (decimal?)movement.Quantity),
            Movements = db.StockMovements.Count(movement => movement.ProductId == product.Id),
            Last = db.StockMovements.Where(movement => movement.ProductId == product.Id).OrderByDescending(movement => movement.Id).Select(movement => (decimal?)movement.BalanceAfter).FirstOrDefault(),
        }).Where(row => row.Balance != null || row.Movements > 0).ToListAsync(cancellationToken);
        return new StockReconciliationResponse(rows.Count, rows
            .Where(row => row.Balance is null || row.Movements == 0 || row.Balance != row.Total || row.Balance != row.Last)
            .Select(row => new StockMismatchResponse(row.Id, row.Code, row.Name, Format(row.Balance), row.Movements == 0 ? null : Format(row.Total), Format(row.Last))).ToList());
    }

    /// <summary>
    /// Por qué una línea no se puede aplicar ahora. Se usa al anotar, al presentar y al autorizar; en este último caso, con las
    /// existencias ya bloqueadas, así que el resultado sigue siendo válido al ejecutar.
    /// </summary>
    private async Task<Dictionary<int, LineProblem>> FindProblemsAsync(StockAdjustment adjustment, IReadOnlyCollection<StockAdjustmentLine> lines, CancellationToken cancellationToken)
    {
        var ids = lines.Select(line => line.ProductId).ToList();
        var products = await db.Products.AsNoTracking().Where(product => ids.Contains(product.Id))
            .Select(product => new { product.Id, product.IsActive, product.UnitCode, product.Unit!.AllowsFractions }).ToDictionaryAsync(product => product.Id, cancellationToken);
        var stock = await db.StockBalances.AsNoTracking().Where(balance => ids.Contains(balance.ProductId))
            .ToDictionaryAsync(balance => balance.ProductId, balance => balance.Quantity, cancellationToken);
        var history = await db.StockMovements.Where(movement => ids.Contains(movement.ProductId)).GroupBy(movement => movement.ProductId)
            .Select(group => new { ProductId = group.Key, LastId = group.Max(movement => movement.Id), LastAt = group.Max(movement => movement.OccurredAt) })
            .ToDictionaryAsync(group => group.ProductId, cancellationToken);
        // Un conteo sin diferencia no deja movimiento, pero también confirma el saldo: se buscan las líneas, no los movimientos.
        var counts = (await db.StockAdjustmentLines.AsNoTracking()
            .Where(line => ids.Contains(line.ProductId) && line.StockAdjustment!.Status == StockAdjustment.Executed && StockAdjustment.Counts.Contains(line.StockAdjustment.Reason))
            .Select(line => new { line.ProductId, line.ObservedAt, line.LastMovementId }).ToListAsync(cancellationToken)).ToLookup(count => count.ProductId);
        var correctedIds = lines.Where(line => line.CorrectedMovementId is not null).Select(line => line.CorrectedMovementId!.Value).ToList();
        var originals = await db.StockMovements.AsNoTracking().Where(movement => correctedIds.Contains(movement.Id)).Select(movement => new
        {
            movement.Id,
            Reason = movement.StockAdjustmentLine == null ? null : movement.StockAdjustmentLine.StockAdjustment!.Reason,
            IsCorrected = db.StockMovements.Any(other => other.CorrectsMovementId == movement.Id),
        }).ToDictionaryAsync(movement => movement.Id, cancellationToken);

        var problems = new Dictionary<int, LineProblem>();
        foreach (var line in lines)
        {
            var product = products[line.ProductId];
            decimal? current = stock.TryGetValue(line.ProductId, out var balance) ? balance : null;
            var last = history.GetValueOrDefault(line.ProductId);
            var difference = line.CorrectedQuantity - (line.RegisteredQuantity ?? 0);
            LineProblem? problem = null;
            if (product.UnitCode != line.UnitCode || (!product.AllowsFractions && (line.CorrectedQuantity % 1 != 0 || difference % 1 != 0)))
            {
                problem = new("unit_changed", "La unidad del producto cambió después de anotarlo. Vuelve a anotar la cantidad.");
            }
            else if (adjustment.Reason == StockAdjustment.InitialLoad)
            {
                problem = !product.IsActive ? new("inactive_product", "El producto está inactivo.")
                    : current is not null || last is not null ? new("already_loaded", AlreadyLoaded) : null;
            }
            else if (current is null || last is null)
            {
                problem = new("no_initial_load", NoInitialLoad);
            }
            else if (adjustment.Reason == StockAdjustment.CountDifference)
            {
                problem = last.LastId != line.LastMovementId || last.LastAt >= line.ObservedAt
                    ? new("count_outdated", "Hubo movimientos después del conteo. Hay que contarlo de nuevo.") : null;
            }
            else if (adjustment.Reason == StockAdjustment.EntryError)
            {
                var original = originals[line.CorrectedMovementId!.Value];
                problem = original.Reason is StockAdjustment.CountDifference or StockAdjustment.EntryError
                        ? new("not_correctable", "Un conteo o una corrección no se corrigen así: registra un nuevo conteo.")
                    : original.IsCorrected ? new("already_corrected", "Ese movimiento ya se corrigió una vez. Si queda una diferencia, registra un conteo.")
                    : counts[line.ProductId].Any(count => count.LastMovementId >= original.Id)
                        ? new("already_counted", "Un conteo posterior ya ajustó este saldo. Corregirlo otra vez lo dejaría mal.") : null;
            }
            else if (counts[line.ProductId].Any(count => count.ObservedAt >= line.ObservedAt))
            {
                problem = new("already_counted", "Un conteo posterior ya incluye esta pérdida. Descontarla otra vez dejaría mal el saldo.");
            }

            if (problem is null && adjustment.Reason != StockAdjustment.InitialLoad && current + difference < 0)
            {
                problem = new("insufficient_stock", InsufficientStock);
            }

            if (problem is not null)
            {
                problems[line.ProductId] = problem;
            }
        }

        return problems;
    }

    /// <summary>Bloquea la solicitud hasta el final de la transacción: dos decisiones o un cambio de líneas simultáneos se atienden uno a la vez.</summary>
    private Task<StockAdjustment?> LockAsync(long id, CancellationToken cancellationToken) =>
        db.StockAdjustments.FromSql($"SELECT * FROM [StockAdjustment] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {id}").SingleOrDefaultAsync(cancellationToken);

    private async Task<(StockAdjustment? Adjustment, ProblemHttpResult? Problem)> LockDraftAsync(long id, int userId, CancellationToken cancellationToken)
    {
        var adjustment = await LockAsync(id, cancellationToken);
        if (adjustment is null || (adjustment.Status is StockAdjustment.Draft or StockAdjustment.Discarded && adjustment.RequestedByUserId != userId))
        {
            return (null, NotFound());
        }

        if (adjustment.RequestedByUserId != userId)
        {
            return (null, ApiProblems.Create(StatusCodes.Status403Forbidden, "not_the_author", "Solo quien creó la solicitud puede cambiarla."));
        }

        return adjustment.Status == StockAdjustment.Draft
            ? (adjustment, null)
            : (null, Conflict("adjustment_not_draft", "La solicitud ya no es un borrador y no se puede cambiar."));
    }

    private async Task<(StockAdjustment? Adjustment, ProblemHttpResult? Problem)> LockPendingAsync(long id, int userId, CancellationToken cancellationToken)
    {
        var adjustment = await LockAsync(id, cancellationToken);
        if (adjustment is null || (adjustment.Status is StockAdjustment.Draft or StockAdjustment.Discarded && adjustment.RequestedByUserId != userId))
        {
            return (null, NotFound());
        }

        if (adjustment.RequestedByUserId == userId)
        {
            return (null, ApiProblems.Create(StatusCodes.Status403Forbidden, "own_request", "No puedes decidir sobre una solicitud que presentaste tú."));
        }

        return adjustment.Status == StockAdjustment.Pending
            ? (adjustment, null)
            : (null, Conflict("already_decided", "La solicitud ya fue autorizada o rechazada."));
    }

    private Task<List<StockAdjustmentLine>> LinesAsync(long id, CancellationToken cancellationToken) =>
        db.StockAdjustmentLines.AsNoTracking().Where(line => line.StockAdjustmentId == id).OrderBy(line => line.ProductId).ToListAsync(cancellationToken);

    private async Task<AdjustmentDetailResponse?> FindByRequestAsync(Guid requestId, int userId, CancellationToken cancellationToken)
    {
        var id = await db.StockAdjustments.Where(adjustment => adjustment.ClientRequestId == requestId && adjustment.RequestedByUserId == userId)
            .Select(adjustment => (long?)adjustment.Id).SingleOrDefaultAsync(cancellationToken);
        return id is null ? null : (await DetailAsync(id.Value, userId, cancellationToken)).Value;
    }

    private static (string? Document, string? Notes) ReadHeader(string? reason, string? documentReference, string? notes, FieldErrors errors) => (
        reason == StockAdjustment.InitialLoad
            ? errors.Required("documentReference", documentReference, StockAdjustmentConfiguration.DocumentReferenceLength)
            : errors.Optional("documentReference", documentReference, StockAdjustmentConfiguration.DocumentReferenceLength),
        reason is StockAdjustment.Shrinkage or StockAdjustment.Damage
            ? errors.Required("notes", notes, StockAdjustmentConfiguration.NoteLength)
            : errors.Optional("notes", notes, StockAdjustmentConfiguration.NoteLength));

    private sealed record LineProblem(string Code, string Message);

    private const string AlreadyLoaded = "El producto ya tiene su carga inicial. Usa un conteo por diferencia.";
    private const string NoInitialLoad = "El producto está «Sin dato»: primero necesita su carga inicial.";
    private const string InsufficientStock = "La existencia quedaría por debajo de cero. Cuenta el producto antes de ajustarlo.";

    private static string? Format(decimal? value) => value is { } quantity ? Quantity.Format(quantity) : null;

    private static ProblemHttpResult Invalid(FieldErrors errors) => errors.ToProblem("invalid_adjustment", "Hay datos de la solicitud que corregir.");

    private static ProblemHttpResult NotFound() => ApiProblems.Create(StatusCodes.Status404NotFound, "adjustment_not_found", "La solicitud no existe.");

    private static ProblemHttpResult Conflict(string code, string title) => ApiProblems.Create(StatusCodes.Status409Conflict, code, title);

    private static ProblemHttpResult Rejected(string code, string title) => ApiProblems.Create(StatusCodes.Status422UnprocessableEntity, code, title);

    /// <summary>Un solo producto con problemas detiene la solicitud completa. Los errores llegan por producto.</summary>
    private static ProblemHttpResult NotApplicable(Dictionary<int, LineProblem> problems, int status)
    {
        var main = problems.Values.FirstOrDefault(problem => problem.Code == "count_outdated") ?? problems.Values.First();
        return ApiProblems.Create(
            status, main.Code, problems.Count == 1 ? main.Message : $"Hay {problems.Count} productos que impiden aplicar la solicitud. No se cambió ninguna existencia.",
            problems.ToDictionary(problem => $"products[{problem.Key}]", problem => problem.Value.Message));
    }
}
