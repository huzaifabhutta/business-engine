using Engine.Contracts.Security;

namespace App.Site.Tests;

/// <summary>Makes any command or query with some content, so that a test can go through all of them.</summary>
internal static class Example
{
    public static object Of(Type type)
    {
        if (Nullable.GetUnderlyingType(type) is { } inner) return Of(inner);
        if (type == typeof(string)) return "1";
        if (type == typeof(Guid)) return Guid.NewGuid();
        if (type == typeof(SecretText)) return new SecretText(new string('1', 40));
        if (type.IsEnum) return Enum.GetValues(type).GetValue(0)!;
        if (type.IsPrimitive || type == typeof(decimal)) return Convert.ChangeType(1, type, System.Globalization.CultureInfo.InvariantCulture);
        if (type.IsArray) return Array.CreateInstance(type.GetElementType()!, 0);
        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>))
            return Activator.CreateInstance(typeof(Dictionary<,>).MakeGenericType(type.GetGenericArguments()))!;
        if (type.IsInterface) return Array.CreateInstance(type.GetGenericArguments()[0], 0);
        if (type.IsValueType) return Activator.CreateInstance(type)!;
        var maker = type.GetConstructors().MaxBy(c => c.GetParameters().Length)!;
        var example = maker.Invoke([.. maker.GetParameters().Select(p => Of(p.ParameterType))]);
        foreach (var property in type.GetProperties().Where(p => p.CanWrite && p.GetValue(example) is null)) property.SetValue(example, Of(property.PropertyType));
        return example;
    }
}
