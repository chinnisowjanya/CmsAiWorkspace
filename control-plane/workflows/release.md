# Release

The factory does not deploy.

The devops agent returns a statement that a person must approve any release and that the factory has no production credentials. There is no deploy tool, no government connection string, and no pipeline step that publishes a generated site.

A generated repository can be built on a machine with the .NET 10 SDK. Pointing `ConnectionStrings:App` at a government database is outside this product. The generated infrastructure note says so.
