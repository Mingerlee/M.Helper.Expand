using System.Linq.Expressions;
using System.Reflection;

namespace M.Simple.EntityFrameworkCore.DataFiltering;

internal static class ExpressionTools
{
    public static Expression Replace(LambdaExpression selector, Expression parameter) =>
        new ParameterReplacer(selector.Parameters[0], parameter).Visit(Unwrap(selector.Body))!;

    public static Expression Unwrap(Expression expression) => expression is UnaryExpression { NodeType: ExpressionType.Convert } convert
        && convert.Type.IsAssignableFrom(convert.Operand.Type)
        ? Unwrap(convert.Operand) : expression;

    public static void ValidatePath(LambdaExpression lambda)
    {
        var expression = Unwrap(lambda.Body);
        while (expression is MemberExpression { Member: PropertyInfo property, Expression: not null } member
            && property.GetMethod?.IsPublic == true && property.GetIndexParameters().Length == 0)
            expression = Unwrap(member.Expression);
        if (expression != lambda.Parameters[0]) throw new ArgumentException("Selectors must be public instance property paths.");
    }

    public static LambdaExpression PathLambda(Type type, string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var parameter = Expression.Parameter(type, "item");
        Expression body = parameter;
        foreach (var part in path.Split('.'))
        {
            var property = body.Type.GetProperty(part, BindingFlags.Instance | BindingFlags.Public)
                ?? throw new ArgumentException($"Property '{part}' was not found on '{body.Type}'.", nameof(path));
            if (property.GetMethod?.IsPublic != true || property.GetIndexParameters().Length != 0)
                throw new ArgumentException($"Property '{part}' is not readable.", nameof(path));
            body = Expression.Property(body, property);
        }
        return Expression.Lambda(body, parameter);
    }

    public static Type ElementType(Type type)
    {
        if (type == typeof(string)) throw new ArgumentException("A string is a scalar, not a collection field.");
        var candidates = type.GetInterfaces().Append(type)
            .Where(x => x.IsGenericType && x.GetGenericTypeDefinition() == typeof(IEnumerable<>))
            .Select(x => x.GenericTypeArguments[0]).Distinct().ToArray();
        return candidates.Length == 1 ? candidates[0] : throw new ArgumentException($"'{type}' must expose one IEnumerable<T> element type.");
    }

    public static bool IsNullable(Type type) => !type.IsValueType || System.Nullable.GetUnderlyingType(type) is not null;
    public static Expression NotNull(Expression body) => Expression.NotEqual(body, Expression.Constant(null, body.Type));

    // Guard intermediate members too, so nested paths are safe under LINQ to Objects.
    public static Expression Guard(Expression member, Expression result, bool includeSelf)
    {
        var guards = new List<Expression>();
        Expression? current = includeSelf ? member : (member as MemberExpression)?.Expression;
        while (current is not null && current is not ParameterExpression)
        {
            if (IsNullable(current.Type)) guards.Add(NotNull(current));
            current = (current as MemberExpression)?.Expression;
        }
        for (var i = 0; i < guards.Count; i++) result = Expression.AndAlso(guards[i], result);
        return result;
    }

    private sealed class ParameterReplacer(ParameterExpression from, Expression to) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == from ? to : base.VisitParameter(node);
    }
}
