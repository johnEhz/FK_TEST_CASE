using System.Text.Json;
using YamlDotNet.Serialization;

namespace ProntoPago.IntegrationTests;

/// <summary>Lector mínimo de docs/api/openapi.yaml: valida una respuesta JSON contra su esquema (campos exactos, obligatorios, tipos y enums).</summary>
public sealed class OpenApiSpec
{
    private readonly Dictionary<object, object> _root;

    private OpenApiSpec(Dictionary<object, object> root) => _root = root;

    public static OpenApiSpec Load()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "docs", "api", "openapi.yaml")))
        {
            dir = dir.Parent;
        }

        var path = Path.Combine(dir?.FullName ?? throw new FileNotFoundException("docs/api/openapi.yaml"), "docs", "api", "openapi.yaml");
        return new OpenApiSpec(new DeserializerBuilder().Build().Deserialize<Dictionary<object, object>>(File.ReadAllText(path)));
    }

    /// <summary>Operaciones documentadas bajo /api/v1 y /health, como "GET /health".</summary>
    public IReadOnlySet<string> Operations() => Map(_root["paths"]).Where(p => p.Key.ToString() is "/health" || p.Key.ToString()!.StartsWith("/api/v1/"))
        .SelectMany(p => Map(p.Value).Keys.Where(m => m.ToString() is "get" or "post" or "put" or "delete")
            .Select(m => $"{m.ToString()!.ToUpperInvariant()} {p.Key}")).ToHashSet();

    /// <summary>Errores de <paramref name="body"/> frente al esquema de la respuesta <paramref name="status"/> de la operación. Vacío si coincide.</summary>
    public List<string> Check(string method, string template, int status, string body)
    {
        var response = Map(Map(Map(Map(_root["paths"])[template])[method.ToLowerInvariant()])["responses"])[status.ToString()];
        var content = Map(response).TryGetValue("content", out var c) ? Map(c) : null;
        var errors = new List<string>();
        if (content is null)
        {
            if (body.Length > 0)
            {
                errors.Add($"{status} no documenta cuerpo y llegó '{body}'");
            }

            return errors;
        }

        var schema = Map(Map(content["application/json"])["schema"]);
        Check(JsonDocument.Parse(body).RootElement, schema, "$", errors);
        return errors;
    }

    private static Dictionary<object, object> Map(object node) => (Dictionary<object, object>)node;

    private Dictionary<object, object> Resolve(Dictionary<object, object> node)
    {
        while (node.TryGetValue("$ref", out var reference))
        {
            var parts = reference.ToString()!.TrimStart('#', '/').Split('/');
            object current = _root;
            foreach (var part in parts)
            {
                current = Map(current)[part];
            }

            node = Map(current);
        }

        return node;
    }

    private void Collect(Dictionary<object, object> node, Dictionary<string, Dictionary<object, object>> props, HashSet<string> required)
    {
        node = Resolve(node);
        if (node.TryGetValue("allOf", out var all))
        {
            foreach (var part in (List<object>)all)
            {
                Collect(Map(part), props, required);
            }
        }

        if (node.TryGetValue("properties", out var p))
        {
            foreach (var (name, schema) in Map(p))
            {
                props[name.ToString()!] = Map(schema);
            }
        }

        if (node.TryGetValue("required", out var r))
        {
            foreach (var name in (List<object>)r)
            {
                required.Add(name.ToString()!);
            }
        }
    }

    private void Check(JsonElement value, Dictionary<object, object> node, string path, List<string> errors)
    {
        node = Resolve(node);
        if (value.ValueKind == JsonValueKind.Null)
        {
            if (!(node.TryGetValue("nullable", out var n) && n.ToString() == "true"))
            {
                errors.Add($"{path}: null no permitido");
            }

            return;
        }

        if (node.TryGetValue("oneOf", out var one))
        {
            var attempts = ((List<object>)one).Select(v => { var e = new List<string>(); Check(value, Map(v), path, e); return e; }).ToList();
            if (attempts.All(e => e.Count > 0))
            {
                errors.Add($"{path}: no coincide con ninguna variante ({string.Join("; ", attempts.SelectMany(e => e).Take(3))})");
            }

            return;
        }

        var props = new Dictionary<string, Dictionary<object, object>>();
        var required = new HashSet<string>();
        Collect(node, props, required);
        var type = node.TryGetValue("type", out var t) ? t.ToString() : props.Count > 0 ? "object" : null;
        switch (type)
        {
            case "object" when value.ValueKind == JsonValueKind.Object:
                foreach (var name in required.Where(r => !value.TryGetProperty(r, out _)))
                {
                    errors.Add($"{path}.{name}: falta (obligatorio)");
                }

                foreach (var member in value.EnumerateObject())
                {
                    if (props.TryGetValue(member.Name, out var child))
                    {
                        Check(member.Value, child, $"{path}.{member.Name}", errors);
                    }
                    else if (props.Count > 0)
                    {
                        errors.Add($"{path}.{member.Name}: campo no documentado");
                    }
                }

                break;
            case "array" when value.ValueKind == JsonValueKind.Array:
                var i = 0;
                foreach (var item in value.EnumerateArray())
                {
                    Check(item, Map(node["items"]), $"{path}[{i++}]", errors);
                }

                break;
            case "string" when value.ValueKind == JsonValueKind.String:
            case "integer" when value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out _):
            case "number" when value.ValueKind == JsonValueKind.Number:
            case "boolean" when value.ValueKind is JsonValueKind.True or JsonValueKind.False:
                if (node.TryGetValue("enum", out var values) && !((List<object>)values).Any(v => v.ToString() == value.ToString()))
                {
                    errors.Add($"{path}: '{value}' fuera del enum");
                }

                break;
            case null:
                break;
            default:
                errors.Add($"{path}: se esperaba {type} y llegó {value.ValueKind}");
                break;
        }
    }
}