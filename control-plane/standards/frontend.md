# Frontend standard

New projects use ASP.NET Core Razor Pages. The reference applications also use Web Forms, MVC areas, jQuery, and Angular-style department screens. Those are sources to read, not the template.

The pilot has two pages, Index and Apply. Apply posts back to itself, runs `InvestorApplicationRules`, and does not save. Saving is the API.

Do not copy `.aspx` markup, ViewState, or department-specific form HTML into a generated project.
