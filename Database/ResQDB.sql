-- ResQDB: creates all tables and seed data (safe to run twice)
IF DB_ID('ResQDB') IS NULL CREATE DATABASE ResQDB;
GO
USE ResQDB;
GO
SET QUOTED_IDENTIFIER ON;
GO
IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetRoles] (
        [Id] nvarchar(450) NOT NULL,
        [Name] nvarchar(256) NULL,
        [NormalizedName] nvarchar(256) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetUsers] (
        [Id] nvarchar(450) NOT NULL,
        [FullName] nvarchar(100) NOT NULL,
        [IsActive] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UserName] nvarchar(256) NULL,
        [NormalizedUserName] nvarchar(256) NULL,
        [Email] nvarchar(256) NULL,
        [NormalizedEmail] nvarchar(256) NULL,
        [EmailConfirmed] bit NOT NULL,
        [PasswordHash] nvarchar(max) NULL,
        [SecurityStamp] nvarchar(max) NULL,
        [ConcurrencyStamp] nvarchar(max) NULL,
        [PhoneNumber] nvarchar(max) NULL,
        [PhoneNumberConfirmed] bit NOT NULL,
        [TwoFactorEnabled] bit NOT NULL,
        [LockoutEnd] datetimeoffset NULL,
        [LockoutEnabled] bit NOT NULL,
        [AccessFailedCount] int NOT NULL,
        CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE TABLE [Categories] (
        [CategoryId] int NOT NULL IDENTITY,
        [CategoryName] nvarchar(100) NOT NULL,
        [Description] nvarchar(300) NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_Categories] PRIMARY KEY ([CategoryId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE TABLE [IncidentStatuses] (
        [StatusId] int NOT NULL IDENTITY,
        [StatusName] nvarchar(30) NOT NULL,
        CONSTRAINT [PK_IncidentStatuses] PRIMARY KEY ([StatusId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE TABLE [Priorities] (
        [PriorityId] int NOT NULL IDENTITY,
        [PriorityName] nvarchar(20) NOT NULL,
        [PriorityLevel] int NOT NULL,
        CONSTRAINT [PK_Priorities] PRIMARY KEY ([PriorityId]),
        CONSTRAINT [CK_Priority_Level] CHECK ([PriorityLevel] BETWEEN 1 AND 4)
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE TABLE [ResponseTeams] (
        [TeamId] int NOT NULL IDENTITY,
        [TeamName] nvarchar(100) NOT NULL,
        [Department] nvarchar(100) NOT NULL,
        [Description] nvarchar(300) NULL,
        [IsAvailable] bit NOT NULL,
        CONSTRAINT [PK_ResponseTeams] PRIMARY KEY ([TeamId])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetRoleClaims] (
        [Id] int NOT NULL IDENTITY,
        [RoleId] nvarchar(450) NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetUserClaims] (
        [Id] int NOT NULL IDENTITY,
        [UserId] nvarchar(450) NOT NULL,
        [ClaimType] nvarchar(max) NULL,
        [ClaimValue] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetUserLogins] (
        [LoginProvider] nvarchar(450) NOT NULL,
        [ProviderKey] nvarchar(450) NOT NULL,
        [ProviderDisplayName] nvarchar(max) NULL,
        [UserId] nvarchar(450) NOT NULL,
        CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
        CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetUserRoles] (
        [UserId] nvarchar(450) NOT NULL,
        [RoleId] nvarchar(450) NOT NULL,
        CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
        CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE TABLE [AspNetUserTokens] (
        [UserId] nvarchar(450) NOT NULL,
        [LoginProvider] nvarchar(450) NOT NULL,
        [Name] nvarchar(450) NOT NULL,
        [Value] nvarchar(max) NULL,
        CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
        CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE TABLE [AuditLogs] (
        [AuditId] int NOT NULL IDENTITY,
        [UserId] nvarchar(450) NULL,
        [Action] nvarchar(100) NOT NULL,
        [EntityName] nvarchar(100) NOT NULL,
        [EntityId] nvarchar(50) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([AuditId]),
        CONSTRAINT [FK_AuditLogs_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE TABLE [Notifications] (
        [NotificationId] int NOT NULL IDENTITY,
        [UserId] nvarchar(450) NOT NULL,
        [Message] nvarchar(500) NOT NULL,
        [NotificationType] nvarchar(50) NOT NULL,
        [IsRead] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Notifications] PRIMARY KEY ([NotificationId]),
        CONSTRAINT [FK_Notifications_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE TABLE [RefreshTokens] (
        [RefreshTokenId] int NOT NULL IDENTITY,
        [UserId] nvarchar(450) NOT NULL,
        [TokenHash] nvarchar(200) NOT NULL,
        [ExpiresAt] datetime2 NOT NULL,
        [RevokedAt] datetime2 NULL,
        CONSTRAINT [PK_RefreshTokens] PRIMARY KEY ([RefreshTokenId]),
        CONSTRAINT [FK_RefreshTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE TABLE [Incidents] (
        [IncidentId] int NOT NULL IDENTITY,
        [ReferenceNumber] nvarchar(20) NOT NULL,
        [Title] nvarchar(150) NOT NULL,
        [Description] nvarchar(2000) NOT NULL,
        [CategoryId] int NOT NULL,
        [PriorityId] int NULL,
        [StatusId] int NOT NULL,
        [ReportedByUserId] nvarchar(450) NOT NULL,
        [Latitude] decimal(9,6) NOT NULL,
        [Longitude] decimal(9,6) NOT NULL,
        [Address] nvarchar(300) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [UpdatedAt] datetime2 NULL,
        CONSTRAINT [PK_Incidents] PRIMARY KEY ([IncidentId]),
        CONSTRAINT [CK_Incident_Latitude] CHECK ([Latitude] BETWEEN -90 AND 90),
        CONSTRAINT [CK_Incident_Longitude] CHECK ([Longitude] BETWEEN -180 AND 180),
        CONSTRAINT [FK_Incidents_AspNetUsers_ReportedByUserId] FOREIGN KEY ([ReportedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Incidents_Categories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [Categories] ([CategoryId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Incidents_IncidentStatuses_StatusId] FOREIGN KEY ([StatusId]) REFERENCES [IncidentStatuses] ([StatusId]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Incidents_Priorities_PriorityId] FOREIGN KEY ([PriorityId]) REFERENCES [Priorities] ([PriorityId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE TABLE [TeamMembers] (
        [TeamMemberId] int NOT NULL IDENTITY,
        [TeamId] int NOT NULL,
        [UserId] nvarchar(450) NOT NULL,
        CONSTRAINT [PK_TeamMembers] PRIMARY KEY ([TeamMemberId]),
        CONSTRAINT [FK_TeamMembers_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_TeamMembers_ResponseTeams_TeamId] FOREIGN KEY ([TeamId]) REFERENCES [ResponseTeams] ([TeamId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE TABLE [AIAnalyses] (
        [AnalysisId] int NOT NULL IDENTITY,
        [IncidentId] int NOT NULL,
        [SuggestedCategory] nvarchar(100) NULL,
        [SuggestedPriority] nvarchar(20) NULL,
        [ConfidenceScore] decimal(5,2) NULL,
        [Summary] nvarchar(500) NULL,
        [DepartmentRecommendation] nvarchar(100) NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_AIAnalyses] PRIMARY KEY ([AnalysisId]),
        CONSTRAINT [FK_AIAnalyses_Incidents_IncidentId] FOREIGN KEY ([IncidentId]) REFERENCES [Incidents] ([IncidentId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE TABLE [IncidentAssignments] (
        [AssignmentId] int NOT NULL IDENTITY,
        [IncidentId] int NOT NULL,
        [TeamId] int NOT NULL,
        [AssignedByUserId] nvarchar(450) NOT NULL,
        [AssignedAt] datetime2 NOT NULL,
        [AssignmentStatus] nvarchar(30) NOT NULL,
        CONSTRAINT [PK_IncidentAssignments] PRIMARY KEY ([AssignmentId]),
        CONSTRAINT [FK_IncidentAssignments_AspNetUsers_AssignedByUserId] FOREIGN KEY ([AssignedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_IncidentAssignments_Incidents_IncidentId] FOREIGN KEY ([IncidentId]) REFERENCES [Incidents] ([IncidentId]) ON DELETE CASCADE,
        CONSTRAINT [FK_IncidentAssignments_ResponseTeams_TeamId] FOREIGN KEY ([TeamId]) REFERENCES [ResponseTeams] ([TeamId]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE TABLE [IncidentImages] (
        [ImageId] int NOT NULL IDENTITY,
        [IncidentId] int NOT NULL,
        [FilePath] nvarchar(300) NOT NULL,
        [UploadedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_IncidentImages] PRIMARY KEY ([ImageId]),
        CONSTRAINT [FK_IncidentImages_Incidents_IncidentId] FOREIGN KEY ([IncidentId]) REFERENCES [Incidents] ([IncidentId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE TABLE [IncidentUpdates] (
        [UpdateId] int NOT NULL IDENTITY,
        [IncidentId] int NOT NULL,
        [UpdatedByUserId] nvarchar(450) NOT NULL,
        [Description] nvarchar(1000) NOT NULL,
        [Status] nvarchar(30) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_IncidentUpdates] PRIMARY KEY ([UpdateId]),
        CONSTRAINT [FK_IncidentUpdates_AspNetUsers_UpdatedByUserId] FOREIGN KEY ([UpdatedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_IncidentUpdates_Incidents_IncidentId] FOREIGN KEY ([IncidentId]) REFERENCES [Incidents] ([IncidentId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'CategoryId', N'CategoryName', N'Description', N'IsActive') AND [object_id] = OBJECT_ID(N'[Categories]'))
        SET IDENTITY_INSERT [Categories] ON;
    EXEC(N'INSERT INTO [Categories] ([CategoryId], [CategoryName], [Description], [IsActive])
    VALUES (1, N''Road Damage'', N''Potholes, cracks and damaged roads'', CAST(1 AS bit)),
    (2, N''Electrical Hazards'', N''Fallen poles, exposed wires'', CAST(1 AS bit)),
    (3, N''Fire or Smoke'', N''Fire or smoke reports'', CAST(1 AS bit)),
    (4, N''Flooding'', N''Water accumulation and flooding'', CAST(1 AS bit)),
    (5, N''Infrastructure Damage'', N''Damaged public buildings and facilities'', CAST(1 AS bit)),
    (6, N''Environmental Issues'', N''Waste, pollution, fallen trees'', CAST(1 AS bit)),
    (7, N''Public Safety Concerns'', N''Unsafe places or situations'', CAST(1 AS bit)),
    (8, N''Other'', N''Other community problems'', CAST(1 AS bit))');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'CategoryId', N'CategoryName', N'Description', N'IsActive') AND [object_id] = OBJECT_ID(N'[Categories]'))
        SET IDENTITY_INSERT [Categories] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'StatusId', N'StatusName') AND [object_id] = OBJECT_ID(N'[IncidentStatuses]'))
        SET IDENTITY_INSERT [IncidentStatuses] ON;
    EXEC(N'INSERT INTO [IncidentStatuses] ([StatusId], [StatusName])
    VALUES (1, N''New''),
    (2, N''UnderReview''),
    (3, N''Approved''),
    (4, N''Rejected''),
    (5, N''Assigned''),
    (6, N''InProgress''),
    (7, N''Resolved''),
    (8, N''Closed''),
    (9, N''Cancelled'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'StatusId', N'StatusName') AND [object_id] = OBJECT_ID(N'[IncidentStatuses]'))
        SET IDENTITY_INSERT [IncidentStatuses] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PriorityId', N'PriorityLevel', N'PriorityName') AND [object_id] = OBJECT_ID(N'[Priorities]'))
        SET IDENTITY_INSERT [Priorities] ON;
    EXEC(N'INSERT INTO [Priorities] ([PriorityId], [PriorityLevel], [PriorityName])
    VALUES (1, 1, N''Low''),
    (2, 2, N''Medium''),
    (3, 3, N''High''),
    (4, 4, N''Critical'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'PriorityId', N'PriorityLevel', N'PriorityName') AND [object_id] = OBJECT_ID(N'[Priorities]'))
        SET IDENTITY_INSERT [Priorities] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AIAnalyses_IncidentId] ON [AIAnalyses] ([IncidentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AspNetRoleClaims_RoleId] ON [AspNetRoleClaims] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [RoleNameIndex] ON [AspNetRoles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AspNetUserRoles_RoleId] ON [AspNetUserRoles] ([RoleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [EmailIndex] ON [AspNetUsers] ([NormalizedEmail]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UserNameIndex] ON [AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_UserId] ON [AuditLogs] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Categories_CategoryName] ON [Categories] ([CategoryName]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_IncidentAssignments_AssignedByUserId] ON [IncidentAssignments] ([AssignedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_IncidentAssignments_IncidentId] ON [IncidentAssignments] ([IncidentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_IncidentAssignments_TeamId] ON [IncidentAssignments] ([TeamId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_IncidentImages_IncidentId] ON [IncidentImages] ([IncidentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Incidents_CategoryId] ON [Incidents] ([CategoryId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Incidents_CreatedAt] ON [Incidents] ([CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Incidents_PriorityId] ON [Incidents] ([PriorityId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Incidents_ReferenceNumber] ON [Incidents] ([ReferenceNumber]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Incidents_ReportedByUserId] ON [Incidents] ([ReportedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Incidents_StatusId] ON [Incidents] ([StatusId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_IncidentStatuses_StatusName] ON [IncidentStatuses] ([StatusName]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_IncidentUpdates_IncidentId] ON [IncidentUpdates] ([IncidentId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_IncidentUpdates_UpdatedByUserId] ON [IncidentUpdates] ([UpdatedByUserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Notifications_UserId_IsRead] ON [Notifications] ([UserId], [IsRead]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Priorities_PriorityName] ON [Priorities] ([PriorityName]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_RefreshTokens_TokenHash] ON [RefreshTokens] ([TokenHash]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_RefreshTokens_UserId] ON [RefreshTokens] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ResponseTeams_TeamName] ON [ResponseTeams] ([TeamName]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TeamMembers_TeamId_UserId] ON [TeamMembers] ([TeamId], [UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_TeamMembers_UserId] ON [TeamMembers] ([UserId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261123125709_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261123125709_InitialCreate', N'10.0.14');
END;

COMMIT;
GO

