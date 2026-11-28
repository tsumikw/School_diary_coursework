CREATE TABLE [AcademicYears] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(30) NOT NULL,
    [Start] date NOT NULL,
    [End] date NOT NULL,
    [IsCurrent] bit NOT NULL,
    CONSTRAINT [PK_AcademicYears] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Year_Dates] CHECK ([End] > [Start])
);
GO


CREATE TABLE [AuditEntries] (
    [Id] int NOT NULL IDENTITY,
    [AtUtc] datetime2 NOT NULL,
    [ActorId] int NULL,
    [Action] nvarchar(1000) NOT NULL,
    CONSTRAINT [PK_AuditEntries] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Subjects] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(100) NOT NULL,
    [ShortName] nvarchar(30) NOT NULL,
    [IsActive] bit NOT NULL,
    CONSTRAINT [PK_Subjects] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Users] (
    [Id] int NOT NULL IDENTITY,
    [Login] nvarchar(64) NOT NULL,
    [NormalizedLogin] nvarchar(64) NOT NULL,
    [PasswordHash] nvarchar(500) NOT NULL,
    [FullName] nvarchar(150) NOT NULL,
    [Role] nvarchar(16) NOT NULL,
    [IsActive] bit NOT NULL,
    [FailedAttempts] int NOT NULL,
    [LockoutUntilUtc] datetime2 NULL,
    [SecurityStamp] nvarchar(max) NOT NULL,
    [Phone] nvarchar(32) NULL,
    [Email] nvarchar(150) NULL,
    [PersonalFileNumber] nvarchar(50) NULL,
    [BirthDate] date NULL,
    CONSTRAINT [PK_Users] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_User_Role] CHECK ([Role] IN ('Admin', 'Teacher', 'Student'))
);
GO


CREATE TABLE [Classes] (
    [Id] int NOT NULL IDENTITY,
    [AcademicYearId] int NOT NULL,
    [Parallel] int NOT NULL,
    [Letter] nvarchar(3) NOT NULL,
    [Capacity] int NOT NULL,
    [FormTeacherId] int NULL,
    CONSTRAINT [PK_Classes] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Class_Capacity] CHECK ([Capacity] BETWEEN 1 AND 50),
    CONSTRAINT [CK_Class_Parallel] CHECK ([Parallel] BETWEEN 1 AND 11),
    CONSTRAINT [FK_Classes_AcademicYears_AcademicYearId] FOREIGN KEY ([AcademicYearId]) REFERENCES [AcademicYears] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Classes_Users_FormTeacherId] FOREIGN KEY ([FormTeacherId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [Enrollments] (
    [Id] int NOT NULL IDENTITY,
    [StudentId] int NOT NULL,
    [SchoolClassId] int NOT NULL,
    [Start] date NOT NULL,
    [OrderNumber] nvarchar(100) NOT NULL,
    [End] date NULL,
    [LeavingReason] nvarchar(300) NULL,
    CONSTRAINT [PK_Enrollments] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Enrollment_Dates] CHECK ([End] IS NULL OR [End] > [Start]),
    CONSTRAINT [FK_Enrollments_Classes_SchoolClassId] FOREIGN KEY ([SchoolClassId]) REFERENCES [Classes] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Enrollments_Users_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [Grades] (
    [Id] int NOT NULL IDENTITY,
    [StudentId] int NOT NULL,
    [SchoolClassId] int NOT NULL,
    [SubjectId] int NOT NULL,
    [TeacherId] int NOT NULL,
    [Date] date NOT NULL,
    [Value] int NOT NULL,
    [WorkType] nvarchar(40) NOT NULL,
    [Comment] nvarchar(500) NULL,
    [ModifiedUtc] datetime2 NOT NULL,
    [Version] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_Grades] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Grade_Value] CHECK ([Value] BETWEEN 2 AND 5),
    CONSTRAINT [FK_Grades_Classes_SchoolClassId] FOREIGN KEY ([SchoolClassId]) REFERENCES [Classes] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Grades_Subjects_SubjectId] FOREIGN KEY ([SubjectId]) REFERENCES [Subjects] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Grades_Users_StudentId] FOREIGN KEY ([StudentId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Grades_Users_TeacherId] FOREIGN KEY ([TeacherId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [Homework] (
    [Id] int NOT NULL IDENTITY,
    [SchoolClassId] int NOT NULL,
    [SubjectId] int NOT NULL,
    [TeacherId] int NOT NULL,
    [AssignedDate] date NOT NULL,
    [DueDate] date NOT NULL,
    [Text] nvarchar(4000) NOT NULL,
    [CreatedUtc] datetime2 NOT NULL,
    [Version] uniqueidentifier NOT NULL,
    CONSTRAINT [PK_Homework] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Homework_Dates] CHECK ([DueDate] >= [AssignedDate]),
    CONSTRAINT [FK_Homework_Classes_SchoolClassId] FOREIGN KEY ([SchoolClassId]) REFERENCES [Classes] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Homework_Subjects_SubjectId] FOREIGN KEY ([SubjectId]) REFERENCES [Subjects] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Homework_Users_TeacherId] FOREIGN KEY ([TeacherId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [Lessons] (
    [Id] int NOT NULL IDENTITY,
    [SchoolClassId] int NOT NULL,
    [SubjectId] int NOT NULL,
    [TeacherId] int NOT NULL,
    [Day] int NOT NULL,
    [Number] int NOT NULL,
    [Room] nvarchar(20) NOT NULL,
    CONSTRAINT [PK_Lessons] PRIMARY KEY ([Id]),
    CONSTRAINT [CK_Lesson_Day] CHECK ([Day] BETWEEN 1 AND 6),
    CONSTRAINT [CK_Lesson_Number] CHECK ([Number] BETWEEN 1 AND 10),
    CONSTRAINT [FK_Lessons_Classes_SchoolClassId] FOREIGN KEY ([SchoolClassId]) REFERENCES [Classes] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Lessons_Subjects_SubjectId] FOREIGN KEY ([SubjectId]) REFERENCES [Subjects] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_Lessons_Users_TeacherId] FOREIGN KEY ([TeacherId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
);
GO


CREATE UNIQUE INDEX [IX_AcademicYears_IsCurrent] ON [AcademicYears] ([IsCurrent]) WHERE [IsCurrent] = 1;
GO


CREATE UNIQUE INDEX [IX_AcademicYears_Name] ON [AcademicYears] ([Name]);
GO


CREATE UNIQUE INDEX [IX_Classes_AcademicYearId_FormTeacherId] ON [Classes] ([AcademicYearId], [FormTeacherId]) WHERE [FormTeacherId] IS NOT NULL;
GO


CREATE UNIQUE INDEX [IX_Classes_AcademicYearId_Parallel_Letter] ON [Classes] ([AcademicYearId], [Parallel], [Letter]);
GO


CREATE INDEX [IX_Classes_FormTeacherId] ON [Classes] ([FormTeacherId]);
GO


CREATE INDEX [IX_Enrollments_SchoolClassId] ON [Enrollments] ([SchoolClassId]);
GO


CREATE UNIQUE INDEX [IX_Enrollments_StudentId] ON [Enrollments] ([StudentId]) WHERE [End] IS NULL;
GO


CREATE INDEX [IX_Grades_SchoolClassId] ON [Grades] ([SchoolClassId]);
GO


CREATE INDEX [IX_Grades_StudentId_Date] ON [Grades] ([StudentId], [Date]);
GO


CREATE INDEX [IX_Grades_SubjectId] ON [Grades] ([SubjectId]);
GO


CREATE INDEX [IX_Grades_TeacherId] ON [Grades] ([TeacherId]);
GO


CREATE INDEX [IX_Homework_SchoolClassId_DueDate] ON [Homework] ([SchoolClassId], [DueDate]);
GO


CREATE INDEX [IX_Homework_SubjectId] ON [Homework] ([SubjectId]);
GO


CREATE INDEX [IX_Homework_TeacherId] ON [Homework] ([TeacherId]);
GO


CREATE UNIQUE INDEX [IX_Lessons_SchoolClassId_Day_Number] ON [Lessons] ([SchoolClassId], [Day], [Number]);
GO


CREATE INDEX [IX_Lessons_SubjectId] ON [Lessons] ([SubjectId]);
GO


CREATE INDEX [IX_Lessons_TeacherId] ON [Lessons] ([TeacherId]);
GO


CREATE UNIQUE INDEX [IX_Subjects_Name] ON [Subjects] ([Name]);
GO


CREATE UNIQUE INDEX [IX_Users_NormalizedLogin] ON [Users] ([NormalizedLogin]);
GO


CREATE UNIQUE INDEX [IX_Users_PersonalFileNumber] ON [Users] ([PersonalFileNumber]) WHERE [PersonalFileNumber] IS NOT NULL;
GO


