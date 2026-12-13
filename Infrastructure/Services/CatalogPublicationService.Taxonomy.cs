using System.Text.Json;

using Domain.Models.Catalog;

using Microsoft.EntityFrameworkCore;

using static Infrastructure.Services.CatalogValidation;
namespace Infrastructure.Services;

public sealed partial class CatalogPublicationService
{
    private async Task Taxonomy(JsonElement manifest, CancellationToken ct)
    {
        var contextId = Id(manifest, "contextId"); var taxonomy = Property(manifest, "taxonomy"); var context = Property(taxonomy, "context");
        var identity = JsonSerializer.Serialize(context.EnumerateObject().OrderBy(x => x.Name, StringComparer.Ordinal).ToDictionary(x => x.Name, x => x.Value));
        await Node("context", contextId, Guid.Empty, 0, identity, "");
        foreach (var unit in Array(taxonomy, "units")) await Node("unit", Id(unit, "unitId"), contextId, Number(unit, "number"), "", Text(unit, "title"));
        foreach (var lesson in Array(taxonomy, "lessons")) await Node("lesson", Id(lesson, "lessonId"), Id(lesson, "unitId"), Number(lesson, "number"), "", Text(lesson, "title"));
        foreach (var skill in Array(taxonomy, "skills")) await Node("skill", Id(skill, "skillClusterId"), Id(skill, "lessonId"), Number(skill, "position"), "", Text(skill, "name"));
        async Task Node(string kind, Guid id, Guid parent, long number, string fields, string description)
        {
            var row = await db.Set<CatalogTaxonomyNode>().SingleOrDefaultAsync(x => x.Kind == kind && x.Id == id, ct);
            if (row == null) db.Add(new CatalogTaxonomyNode { Kind = kind, Id = id, ContextId = contextId, ParentId = parent, Number = number, IdentityJson = fields, Description = description });
            else { if (row.ContextId != contextId || row.ParentId != parent || row.Number != number || row.IdentityJson != fields) throw Conflict("Taxonomy UUID ownership or numeric identity differs."); row.Description = description; }
        }
    }
}
