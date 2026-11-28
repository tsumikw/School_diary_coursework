CREATE TABLE "AcademicYears" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_AcademicYears" PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT NOT NULL,
    "Start" TEXT NOT NULL,
    "End" TEXT NOT NULL,
    "IsCurrent" INTEGER NOT NULL,
    CONSTRAINT "CK_Year_Dates" CHECK ([End] > [Start])
);


CREATE TABLE "AuditEntries" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_AuditEntries" PRIMARY KEY AUTOINCREMENT,
    "AtUtc" TEXT NOT NULL,
    "ActorId" INTEGER NULL,
    "Action" TEXT NOT NULL
);


CREATE TABLE "Subjects" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Subjects" PRIMARY KEY AUTOINCREMENT,
    "Name" TEXT NOT NULL,
    "ShortName" TEXT NOT NULL,
    "IsActive" INTEGER NOT NULL
);


CREATE TABLE "Users" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Users" PRIMARY KEY AUTOINCREMENT,
    "Login" TEXT NOT NULL,
    "NormalizedLogin" TEXT NOT NULL,
    "PasswordHash" TEXT NOT NULL,
    "FullName" TEXT NOT NULL,
    "Role" TEXT NOT NULL,
    "IsActive" INTEGER NOT NULL,
    "FailedAttempts" INTEGER NOT NULL,
    "LockoutUntilUtc" TEXT NULL,
    "SecurityStamp" TEXT NOT NULL,
    "Phone" TEXT NULL,
    "Email" TEXT NULL,
    "PersonalFileNumber" TEXT NULL,
    "BirthDate" TEXT NULL,
    CONSTRAINT "CK_User_Role" CHECK ([Role] IN ('Admin', 'Teacher', 'Student'))
);


CREATE TABLE "Classes" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Classes" PRIMARY KEY AUTOINCREMENT,
    "AcademicYearId" INTEGER NOT NULL,
    "Parallel" INTEGER NOT NULL,
    "Letter" TEXT NOT NULL,
    "Capacity" INTEGER NOT NULL,
    "FormTeacherId" INTEGER NULL,
    CONSTRAINT "CK_Class_Capacity" CHECK ([Capacity] BETWEEN 1 AND 50),
    CONSTRAINT "CK_Class_Parallel" CHECK ([Parallel] BETWEEN 1 AND 11),
    CONSTRAINT "FK_Classes_AcademicYears_AcademicYearId" FOREIGN KEY ("AcademicYearId") REFERENCES "AcademicYears" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_Classes_Users_FormTeacherId" FOREIGN KEY ("FormTeacherId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
);


CREATE TABLE "Enrollments" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Enrollments" PRIMARY KEY AUTOINCREMENT,
    "StudentId" INTEGER NOT NULL,
    "SchoolClassId" INTEGER NOT NULL,
    "Start" TEXT NOT NULL,
    "OrderNumber" TEXT NOT NULL,
    "End" TEXT NULL,
    "LeavingReason" TEXT NULL,
    CONSTRAINT "CK_Enrollment_Dates" CHECK ([End] IS NULL OR [End] > [Start]),
    CONSTRAINT "FK_Enrollments_Classes_SchoolClassId" FOREIGN KEY ("SchoolClassId") REFERENCES "Classes" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_Enrollments_Users_StudentId" FOREIGN KEY ("StudentId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
);


CREATE TABLE "Grades" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Grades" PRIMARY KEY AUTOINCREMENT,
    "StudentId" INTEGER NOT NULL,
    "SchoolClassId" INTEGER NOT NULL,
    "SubjectId" INTEGER NOT NULL,
    "TeacherId" INTEGER NOT NULL,
    "Date" TEXT NOT NULL,
    "Value" INTEGER NOT NULL,
    "WorkType" TEXT NOT NULL,
    "Comment" TEXT NULL,
    "ModifiedUtc" TEXT NOT NULL,
    "Version" TEXT NOT NULL,
    CONSTRAINT "CK_Grade_Value" CHECK ([Value] BETWEEN 2 AND 5),
    CONSTRAINT "FK_Grades_Classes_SchoolClassId" FOREIGN KEY ("SchoolClassId") REFERENCES "Classes" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_Grades_Subjects_SubjectId" FOREIGN KEY ("SubjectId") REFERENCES "Subjects" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_Grades_Users_StudentId" FOREIGN KEY ("StudentId") REFERENCES "Users" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_Grades_Users_TeacherId" FOREIGN KEY ("TeacherId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
);


CREATE TABLE "Homework" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Homework" PRIMARY KEY AUTOINCREMENT,
    "SchoolClassId" INTEGER NOT NULL,
    "SubjectId" INTEGER NOT NULL,
    "TeacherId" INTEGER NOT NULL,
    "AssignedDate" TEXT NOT NULL,
    "DueDate" TEXT NOT NULL,
    "Text" TEXT NOT NULL,
    "CreatedUtc" TEXT NOT NULL,
    "Version" TEXT NOT NULL,
    CONSTRAINT "CK_Homework_Dates" CHECK ([DueDate] >= [AssignedDate]),
    CONSTRAINT "FK_Homework_Classes_SchoolClassId" FOREIGN KEY ("SchoolClassId") REFERENCES "Classes" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_Homework_Subjects_SubjectId" FOREIGN KEY ("SubjectId") REFERENCES "Subjects" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_Homework_Users_TeacherId" FOREIGN KEY ("TeacherId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
);


CREATE TABLE "Lessons" (
    "Id" INTEGER NOT NULL CONSTRAINT "PK_Lessons" PRIMARY KEY AUTOINCREMENT,
    "SchoolClassId" INTEGER NOT NULL,
    "SubjectId" INTEGER NOT NULL,
    "TeacherId" INTEGER NOT NULL,
    "Day" INTEGER NOT NULL,
    "Number" INTEGER NOT NULL,
    "Room" TEXT NOT NULL,
    CONSTRAINT "CK_Lesson_Day" CHECK ([Day] BETWEEN 1 AND 6),
    CONSTRAINT "CK_Lesson_Number" CHECK ([Number] BETWEEN 1 AND 10),
    CONSTRAINT "FK_Lessons_Classes_SchoolClassId" FOREIGN KEY ("SchoolClassId") REFERENCES "Classes" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_Lessons_Subjects_SubjectId" FOREIGN KEY ("SubjectId") REFERENCES "Subjects" ("Id") ON DELETE RESTRICT,
    CONSTRAINT "FK_Lessons_Users_TeacherId" FOREIGN KEY ("TeacherId") REFERENCES "Users" ("Id") ON DELETE RESTRICT
);


CREATE UNIQUE INDEX "IX_AcademicYears_IsCurrent" ON "AcademicYears" ("IsCurrent") WHERE [IsCurrent] = 1;


CREATE UNIQUE INDEX "IX_AcademicYears_Name" ON "AcademicYears" ("Name");


CREATE UNIQUE INDEX "IX_Classes_AcademicYearId_FormTeacherId" ON "Classes" ("AcademicYearId", "FormTeacherId") WHERE [FormTeacherId] IS NOT NULL;


CREATE UNIQUE INDEX "IX_Classes_AcademicYearId_Parallel_Letter" ON "Classes" ("AcademicYearId", "Parallel", "Letter");


CREATE INDEX "IX_Classes_FormTeacherId" ON "Classes" ("FormTeacherId");


CREATE INDEX "IX_Enrollments_SchoolClassId" ON "Enrollments" ("SchoolClassId");


CREATE UNIQUE INDEX "IX_Enrollments_StudentId" ON "Enrollments" ("StudentId") WHERE [End] IS NULL;


CREATE INDEX "IX_Grades_SchoolClassId" ON "Grades" ("SchoolClassId");


CREATE INDEX "IX_Grades_StudentId_Date" ON "Grades" ("StudentId", "Date");


CREATE INDEX "IX_Grades_SubjectId" ON "Grades" ("SubjectId");


CREATE INDEX "IX_Grades_TeacherId" ON "Grades" ("TeacherId");


CREATE INDEX "IX_Homework_SchoolClassId_DueDate" ON "Homework" ("SchoolClassId", "DueDate");


CREATE INDEX "IX_Homework_SubjectId" ON "Homework" ("SubjectId");


CREATE INDEX "IX_Homework_TeacherId" ON "Homework" ("TeacherId");


CREATE UNIQUE INDEX "IX_Lessons_SchoolClassId_Day_Number" ON "Lessons" ("SchoolClassId", "Day", "Number");


CREATE INDEX "IX_Lessons_SubjectId" ON "Lessons" ("SubjectId");


CREATE INDEX "IX_Lessons_TeacherId" ON "Lessons" ("TeacherId");


CREATE UNIQUE INDEX "IX_Subjects_Name" ON "Subjects" ("Name");


CREATE UNIQUE INDEX "IX_Users_NormalizedLogin" ON "Users" ("NormalizedLogin");


CREATE UNIQUE INDEX "IX_Users_PersonalFileNumber" ON "Users" ("PersonalFileNumber") WHERE [PersonalFileNumber] IS NOT NULL;


