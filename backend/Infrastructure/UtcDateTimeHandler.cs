using System.Data;
using Dapper;

namespace SnookerClubApi.Infrastructure;

/// <summary>Marks every date read from the database as UTC, so browsers show it in the right time zone.</summary>
public class UtcDateTimeHandler : SqlMapper.TypeHandler<DateTime>
{
    public static void Register()
    {
        SqlMapper.RemoveTypeMap(typeof(DateTime));
        SqlMapper.RemoveTypeMap(typeof(DateTime?));
        SqlMapper.AddTypeHandler(new UtcDateTimeHandler());
    }

    public override DateTime Parse(object value) => DateTime.SpecifyKind((DateTime)value, DateTimeKind.Utc);

    public override void SetValue(IDbDataParameter parameter, DateTime value)
    {
        parameter.DbType = DbType.DateTime2;
        parameter.Value = value;
    }
}
