namespace EodbFactory.Generation;

public static class DatabaseScript
{
    public static string InvestorApplication() => """
        CREATE TABLE investor_application (
          id TEXT NOT NULL PRIMARY KEY,
          investor_name TEXT NOT NULL,
          email TEXT NOT NULL,
          mobile TEXT NOT NULL,
          unit_name TEXT NULL,
          status TEXT NOT NULL,
          state_code TEXT NOT NULL
        );
        """;
}