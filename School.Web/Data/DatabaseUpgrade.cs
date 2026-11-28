using Microsoft.EntityFrameworkCore;

namespace School.Web.Data;

// Additive, idempotent upgrade for databases created by the original coursework version.
// Existing tables and user data are never recreated or deleted.
public static class DatabaseUpgrade
{
    public static Task ApplyAsync(SchoolDbContext db) => db.Database.ExecuteSqlRawAsync(
        db.Database.IsSqlServer() ? """
        IF OBJECT_ID(N'[Homework]', N'U') IS NULL
        BEGIN
            CREATE TABLE [Homework] (
                [Id] int IDENTITY(1,1) NOT NULL PRIMARY KEY,
                [SchoolClassId] int NOT NULL REFERENCES [Classes]([Id]),
                [SubjectId] int NOT NULL REFERENCES [Subjects]([Id]),
                [TeacherId] int NOT NULL REFERENCES [Users]([Id]),
                [AssignedDate] date NOT NULL,
                [DueDate] date NOT NULL,
                [Text] nvarchar(4000) NOT NULL,
                [CreatedUtc] datetime2 NOT NULL,
                [Version] uniqueidentifier NOT NULL,
                CONSTRAINT [CK_Homework_Dates] CHECK ([DueDate] >= [AssignedDate])
            );
            CREATE INDEX [IX_Homework_SchoolClassId_DueDate] ON [Homework] ([SchoolClassId], [DueDate]);
            CREATE INDEX [IX_Homework_SubjectId] ON [Homework] ([SubjectId]);
            CREATE INDEX [IX_Homework_TeacherId] ON [Homework] ([TeacherId]);
        END
        """ : """
        CREATE TABLE IF NOT EXISTS "Homework" (
            "Id" INTEGER NOT NULL CONSTRAINT "PK_Homework" PRIMARY KEY AUTOINCREMENT,
            "SchoolClassId" INTEGER NOT NULL REFERENCES "Classes"("Id") ON DELETE RESTRICT,
            "SubjectId" INTEGER NOT NULL REFERENCES "Subjects"("Id") ON DELETE RESTRICT,
            "TeacherId" INTEGER NOT NULL REFERENCES "Users"("Id") ON DELETE RESTRICT,
            "AssignedDate" TEXT NOT NULL, "DueDate" TEXT NOT NULL,
            "Text" TEXT NOT NULL, "CreatedUtc" TEXT NOT NULL, "Version" TEXT NOT NULL,
            CONSTRAINT "CK_Homework_Dates" CHECK ("DueDate" >= "AssignedDate")
        );
        CREATE INDEX IF NOT EXISTS "IX_Homework_SchoolClassId_DueDate" ON "Homework" ("SchoolClassId", "DueDate");
        CREATE INDEX IF NOT EXISTS "IX_Homework_SubjectId" ON "Homework" ("SubjectId");
        CREATE INDEX IF NOT EXISTS "IX_Homework_TeacherId" ON "Homework" ("TeacherId");
        """);
}
