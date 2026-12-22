using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WebApplication1.Data.Migrations
{
    /// <inheritdoc />
    public partial class OganiImprovementFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF COL_LENGTH('Products', 'IsHot') IS NULL ALTER TABLE [Products] ADD [IsHot] bit NOT NULL CONSTRAINT [DF_Products_IsHot] DEFAULT CAST(0 AS bit);");
            migrationBuilder.Sql("IF COL_LENGTH('Products', 'IsVisible') IS NULL ALTER TABLE [Products] ADD [IsVisible] bit NOT NULL CONSTRAINT [DF_Products_IsVisible] DEFAULT CAST(1 AS bit);");
            migrationBuilder.Sql("IF COL_LENGTH('Products', 'SoldCount') IS NULL ALTER TABLE [Products] ADD [SoldCount] int NOT NULL CONSTRAINT [DF_Products_SoldCount] DEFAULT 0;");
            migrationBuilder.Sql("IF COL_LENGTH('Products', 'Stock') IS NULL ALTER TABLE [Products] ADD [Stock] int NOT NULL CONSTRAINT [DF_Products_Stock] DEFAULT 0;");
            migrationBuilder.Sql("IF COL_LENGTH('Orders', 'DiscountAmount') IS NULL ALTER TABLE [Orders] ADD [DiscountAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_Orders_DiscountAmount] DEFAULT 0;");
            migrationBuilder.Sql("IF COL_LENGTH('Orders', 'VoucherCode') IS NULL ALTER TABLE [Orders] ADD [VoucherCode] nvarchar(max) NULL;");
            migrationBuilder.Sql("IF COL_LENGTH('AspNetUsers', 'Address1') IS NULL ALTER TABLE [AspNetUsers] ADD [Address1] nvarchar(max) NULL;");
            migrationBuilder.Sql("IF COL_LENGTH('AspNetUsers', 'Address2') IS NULL ALTER TABLE [AspNetUsers] ADD [Address2] nvarchar(max) NULL;");
            migrationBuilder.Sql("IF COL_LENGTH('AspNetUsers', 'BankAccountInfo') IS NULL ALTER TABLE [AspNetUsers] ADD [BankAccountInfo] nvarchar(max) NULL;");
            migrationBuilder.Sql("IF COL_LENGTH('AspNetUsers', 'CustomerRank') IS NULL ALTER TABLE [AspNetUsers] ADD [CustomerRank] nvarchar(max) NULL;");
            migrationBuilder.Sql("IF COL_LENGTH('AspNetUsers', 'RewardPoints') IS NULL ALTER TABLE [AspNetUsers] ADD [RewardPoints] int NOT NULL CONSTRAINT [DF_AspNetUsers_RewardPoints] DEFAULT 0;");
            migrationBuilder.Sql("IF COL_LENGTH('AspNetUsers', 'RoleName') IS NULL ALTER TABLE [AspNetUsers] ADD [RoleName] nvarchar(max) NULL;");

            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[ChatMessages]', N'U') IS NULL
BEGIN
    CREATE TABLE [ChatMessages] (
        [Id] int NOT NULL IDENTITY,
        [SenderId] nvarchar(max) NULL,
        [SenderName] nvarchar(max) NULL,
        [Message] nvarchar(max) NOT NULL,
        [IsAdminReply] bit NOT NULL,
        [Timestamp] datetime2 NOT NULL,
        [SessionId] nvarchar(max) NULL,
        CONSTRAINT [PK_ChatMessages] PRIMARY KEY ([Id])
    );
END");

            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[ProductQuestions]', N'U') IS NULL
BEGIN
    CREATE TABLE [ProductQuestions] (
        [Id] int NOT NULL IDENTITY,
        [ProductId] int NOT NULL,
        [UserEmail] nvarchar(max) NULL,
        [UserName] nvarchar(max) NULL,
        [QuestionText] nvarchar(max) NOT NULL,
        [AnswerText] nvarchar(max) NULL,
        [CreatedAt] datetime2 NOT NULL,
        [IsAnswered] bit NOT NULL,
        CONSTRAINT [PK_ProductQuestions] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ProductQuestions_Products_ProductId] FOREIGN KEY ([ProductId]) REFERENCES [Products] ([Id]) ON DELETE CASCADE
    );
END");

            migrationBuilder.Sql(@"
IF OBJECT_ID(N'[Vouchers]', N'U') IS NULL
BEGIN
    CREATE TABLE [Vouchers] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(max) NOT NULL,
        [DiscountPercent] decimal(18,2) NOT NULL,
        [DiscountAmount] decimal(18,2) NOT NULL,
        [MinOrderAmount] decimal(18,2) NOT NULL,
        [ExpiryDate] datetime2 NOT NULL,
        [IsActive] bit NOT NULL,
        [Quantity] int NOT NULL,
        CONSTRAINT [PK_Vouchers] PRIMARY KEY ([Id])
    );
END");

            migrationBuilder.Sql("IF OBJECT_ID(N'[ProductQuestions]', N'U') IS NOT NULL AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ProductQuestions_ProductId' AND object_id = OBJECT_ID(N'[ProductQuestions]')) CREATE INDEX [IX_ProductQuestions_ProductId] ON [ProductQuestions] ([ProductId]);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF OBJECT_ID(N'[ChatMessages]', N'U') IS NOT NULL DROP TABLE [ChatMessages];");
            migrationBuilder.Sql("IF OBJECT_ID(N'[ProductQuestions]', N'U') IS NOT NULL DROP TABLE [ProductQuestions];");
            migrationBuilder.Sql("IF OBJECT_ID(N'[Vouchers]', N'U') IS NOT NULL DROP TABLE [Vouchers];");
            migrationBuilder.Sql("IF COL_LENGTH('Products', 'IsHot') IS NOT NULL ALTER TABLE [Products] DROP COLUMN [IsHot];");
            migrationBuilder.Sql("IF COL_LENGTH('Products', 'IsVisible') IS NOT NULL ALTER TABLE [Products] DROP COLUMN [IsVisible];");
            migrationBuilder.Sql("IF COL_LENGTH('Products', 'SoldCount') IS NOT NULL ALTER TABLE [Products] DROP COLUMN [SoldCount];");
            migrationBuilder.Sql("IF COL_LENGTH('Products', 'Stock') IS NOT NULL ALTER TABLE [Products] DROP COLUMN [Stock];");
            migrationBuilder.Sql("IF COL_LENGTH('Orders', 'DiscountAmount') IS NOT NULL ALTER TABLE [Orders] DROP COLUMN [DiscountAmount];");
            migrationBuilder.Sql("IF COL_LENGTH('Orders', 'VoucherCode') IS NOT NULL ALTER TABLE [Orders] DROP COLUMN [VoucherCode];");
            migrationBuilder.Sql("IF COL_LENGTH('AspNetUsers', 'Address1') IS NOT NULL ALTER TABLE [AspNetUsers] DROP COLUMN [Address1];");
            migrationBuilder.Sql("IF COL_LENGTH('AspNetUsers', 'Address2') IS NOT NULL ALTER TABLE [AspNetUsers] DROP COLUMN [Address2];");
            migrationBuilder.Sql("IF COL_LENGTH('AspNetUsers', 'BankAccountInfo') IS NOT NULL ALTER TABLE [AspNetUsers] DROP COLUMN [BankAccountInfo];");
            migrationBuilder.Sql("IF COL_LENGTH('AspNetUsers', 'CustomerRank') IS NOT NULL ALTER TABLE [AspNetUsers] DROP COLUMN [CustomerRank];");
            migrationBuilder.Sql("IF COL_LENGTH('AspNetUsers', 'RewardPoints') IS NOT NULL ALTER TABLE [AspNetUsers] DROP COLUMN [RewardPoints];");
            migrationBuilder.Sql("IF COL_LENGTH('AspNetUsers', 'RoleName') IS NOT NULL ALTER TABLE [AspNetUsers] DROP COLUMN [RoleName];");
        }
    }
}
