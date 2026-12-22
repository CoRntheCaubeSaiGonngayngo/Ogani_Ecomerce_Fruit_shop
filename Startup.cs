using IdentityServer4.Models;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.OpenApi.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WebApplication1.Data;
using WebApplication1.Data.Entities;
using WebApplication1.IdentityServer;
using WebApplication1.Models;
using WebApplication1.Services;

namespace WebApplication1
{
    public class Startup
    {
        public Startup(IConfiguration configuration)
        {
            Configuration = configuration;
        }

        public IConfiguration Configuration { get; }

        public void ConfigureServices(IServiceCollection services)
        {
            services.Configure<SePaySettings>(Configuration.GetSection("SePay"));
            services.AddScoped<ISePayPaymentService, SePayPaymentService>();

            services.AddDistributedMemoryCache();
            // CẤU HÌNH LẠI SESSION (Né IdentityServer)
            services.AddSession(options =>
            {
                options.IdleTimeout = TimeSpan.FromMinutes(30);
                options.Cookie.HttpOnly = true;
                options.Cookie.IsEssential = true;
                options.Cookie.Name = ".Ogani.CartSession"; // Đặt tên riêng để không bị đụng hàng
            });

            services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();

            var dataProtectionKeysPath = System.IO.Path.Combine(AppContext.BaseDirectory, "DataProtectionKeys");
            System.IO.Directory.CreateDirectory(dataProtectionKeysPath);
            services.AddDataProtection()
                .PersistKeysToFileSystem(new System.IO.DirectoryInfo(dataProtectionKeysPath))
                .SetApplicationName("OganiWebApplication1");

            services.AddDbContextPool<ManageAppDbContext>(options =>
               options.UseSqlServer(Configuration.GetConnectionString("DefaultConnection")));

            services.AddIdentity<ManageUser, IdentityRole>(options =>
            {
                options.SignIn.RequireConfirmedAccount = false;
                options.SignIn.RequireConfirmedEmail = false;
                options.User.RequireUniqueEmail = true;
            })
                .AddEntityFrameworkStores<ManageAppDbContext>()
                .AddDefaultTokenProviders();

            services.ConfigureApplicationCookie(options =>
            {
                options.LoginPath = "/Account/Login";
                options.LogoutPath = "/Account/Logout";
                options.AccessDeniedPath = "/Account/AccessDenied";
                options.Cookie.HttpOnly = true;
                options.Cookie.Path = "/";
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                options.ExpireTimeSpan = TimeSpan.FromDays(14);
                options.SlidingExpiration = true;
            });

            var builder = services.AddIdentityServer(options =>
            {
                options.Events.RaiseErrorEvents = true;
                options.Events.RaiseInformationEvents = true;
                options.Events.RaiseFailureEvents = true;
                options.Events.RaiseSuccessEvents = true;
            })
            .AddInMemoryApiResources(Config.Apis)
            .AddInMemoryClients(Config.Clients)
            .AddInMemoryIdentityResources(Config.Ids)
            .AddInMemoryApiScopes(Config.ApiScopes)
            .AddAspNetIdentity<ManageUser>()
            .AddDeveloperSigningCredential();

            services.AddTransient<IEmailSender, EmailSenderService>();

            services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = "OganiAuth";
                options.DefaultSignInScheme = "OganiAuth";
                options.DefaultChallengeScheme = "OganiAuth";
            })
                .AddCookie("OganiAuth", options =>
                {
                    options.LoginPath = "/Account/Login";
                    options.LogoutPath = "/Account/Logout";
                    options.AccessDeniedPath = "/Account/AccessDenied";
                    options.Cookie.Name = ".Ogani.Auth";
                    options.Cookie.HttpOnly = true;
                    options.Cookie.Path = "/";
                    options.Cookie.SameSite = SameSiteMode.Lax;
                    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
                    options.ExpireTimeSpan = TimeSpan.FromDays(14);
                    options.SlidingExpiration = true;
                })
                .AddGoogle(googleOptions =>
                {
                    IConfigurationSection googleAuthNSection = Configuration.GetSection("Authentication:Google");
                    googleOptions.ClientId = googleAuthNSection["ClientId"];
                    googleOptions.ClientSecret = googleAuthNSection["ClientSecret"];
                    googleOptions.SignInScheme = IdentityConstants.ExternalScheme;
                })
                .AddFacebook(facebookOptions =>
                {
                    IConfigurationSection facebookAuthNSection = Configuration.GetSection("Authentication:Facebook");
                    facebookOptions.AppId = facebookAuthNSection["AppId"];
                    facebookOptions.AppSecret = facebookAuthNSection["AppSecret"];
                    facebookOptions.CallbackPath = "/sigin-facbook";
                    facebookOptions.SignInScheme = IdentityConstants.ExternalScheme;
                })
                .AddLocalApi("Bearer", option =>
                {
                    option.ExpectedScope = "api.WebApp";
                });

            services.AddAuthorization(options =>
            {
                options.AddPolicy("Bearer", policy =>
                {
                    policy.AddAuthenticationSchemes("Bearer");
                    policy.RequireAuthenticatedUser();
                });
            });

            services.AddRazorPages();

            services.AddControllersWithViews();

            services.AddTransient<IEmailSender, EmailSenderService>();
            services.Configure<EmailSettings>(Configuration.GetSection("EmailSettings"));
            services.AddTransient<IViewRenderService, ViewRenderService>();
            services.AddTransient<ICacheService, DistributedCacheService>();

            services.AddSwaggerGen(c =>
            {
                c.SwaggerDoc("v1", new OpenApiInfo { Title = "WebApp Space Api", Version = "v1" });

                c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.OAuth2,
                    Flows = new OpenApiOAuthFlows
                    {
                        Implicit = new OpenApiOAuthFlow
                        {
                            AuthorizationUrl = new Uri(Configuration["AuthorityUrl"] + "/connect/authorize"),
                            Scopes = new Dictionary<string, string> { { "api.WebApp", "WebApp API" } }
                        },
                    },
                });

                c.AddSecurityRequirement(new OpenApiSecurityRequirement
                {
                    {
                        new OpenApiSecurityScheme
                        {
                            Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
                        },
                        new List<string>{ "api.WebApp" }
                    }
                });
            });

           
        }

        public void Configure(IApplicationBuilder app, IWebHostEnvironment env)
        {
            var cultureInfo = new System.Globalization.CultureInfo("vi-VN");
            System.Globalization.CultureInfo.DefaultThreadCurrentCulture = cultureInfo;
            System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = cultureInfo;

            if (env.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
            }
            else
            {
                app.UseExceptionHandler("/Error");
                app.UseHsts();
            }

            if (!env.IsDevelopment())
            {
                app.UseHttpsRedirection();
            }

            app.UseStaticFiles();

            // === ĐÂY LÀ THỨ TỰ BẮT BUỘC PHẢI CHUẨN XÁC ===
            app.UseRouting(); // 1. Phải khai báo đường đi trước

            app.UseSession(); // 2. Kích hoạt Session ngay sau khi có đường đi

            app.UseAuthentication(); // 3. Đọc cookie đăng nhập trước khi render layout/controller
            app.UseAuthorization();
            // =============================================

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllerRoute(
                    name: "areas",
                    pattern: "{area:exists}/{controller=Home}/{action=Index}/{id?}");

                endpoints.MapControllerRoute(
                    name: "default",
                    pattern: "{controller=Home}/{action=Index}/{id?}");

                endpoints.MapDefaultControllerRoute();
                endpoints.MapRazorPages();
            });

            app.UseSwagger();
            app.UseSwaggerUI(c =>
            {
                c.OAuthClientId("swagger");
                c.SwaggerEndpoint("/swagger/v1/swagger.json", "WebApp Space Api V1");
            });

            using (var scope = app.ApplicationServices.CreateScope())
            {
                var serviceProvider = scope.ServiceProvider;
                EnsureDatabaseCompatibility(serviceProvider).Wait();
                CreateAdminAccount(serviceProvider).Wait();
                SeedProductData(serviceProvider).Wait();
                SeedVoucherData(serviceProvider).Wait();
                BackfillProductVisibilityAndStock(serviceProvider).Wait();
            }
        }

        private async Task EnsureDatabaseCompatibility(IServiceProvider serviceProvider)
        {
            var context = serviceProvider.GetRequiredService<ManageAppDbContext>();

            await context.Database.ExecuteSqlRawAsync(@"
IF OBJECT_ID(N'[Vouchers]', N'U') IS NULL
BEGIN
    CREATE TABLE [Vouchers] (
        [Id] int NOT NULL IDENTITY,
        [Code] nvarchar(max) NOT NULL,
        [DiscountPercent] decimal(18,2) NOT NULL CONSTRAINT [DF_Vouchers_DiscountPercent] DEFAULT 0,
        [DiscountAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_Vouchers_DiscountAmount] DEFAULT 0,
        [MinOrderAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_Vouchers_MinOrderAmount] DEFAULT 0,
        [ExpiryDate] datetime2 NOT NULL CONSTRAINT [DF_Vouchers_ExpiryDate] DEFAULT GETDATE(),
        [IsActive] bit NOT NULL CONSTRAINT [DF_Vouchers_IsActive] DEFAULT CAST(1 AS bit),
        [Quantity] int NOT NULL CONSTRAINT [DF_Vouchers_Quantity] DEFAULT 0,
        [EligibleUserEmails] nvarchar(max) NULL,
        [RequiredCustomerRank] nvarchar(max) NULL,
        [MinRewardPoints] int NOT NULL CONSTRAINT [DF_Vouchers_MinRewardPoints] DEFAULT 0,
        CONSTRAINT [PK_Vouchers] PRIMARY KEY ([Id])
    );
END
ELSE
BEGIN
    IF COL_LENGTH('Vouchers', 'Code') IS NULL ALTER TABLE [Vouchers] ADD [Code] nvarchar(max) NOT NULL CONSTRAINT [DF_Vouchers_Code] DEFAULT '';
    IF COL_LENGTH('Vouchers', 'DiscountPercent') IS NULL ALTER TABLE [Vouchers] ADD [DiscountPercent] decimal(18,2) NOT NULL CONSTRAINT [DF_Vouchers_DiscountPercent] DEFAULT 0;
    IF COL_LENGTH('Vouchers', 'DiscountAmount') IS NULL ALTER TABLE [Vouchers] ADD [DiscountAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_Vouchers_DiscountAmount] DEFAULT 0;
    IF COL_LENGTH('Vouchers', 'MinOrderAmount') IS NULL ALTER TABLE [Vouchers] ADD [MinOrderAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_Vouchers_MinOrderAmount] DEFAULT 0;
    IF COL_LENGTH('Vouchers', 'ExpiryDate') IS NULL ALTER TABLE [Vouchers] ADD [ExpiryDate] datetime2 NOT NULL CONSTRAINT [DF_Vouchers_ExpiryDate] DEFAULT DATEADD(month, 1, GETDATE());
    IF COL_LENGTH('Vouchers', 'IsActive') IS NULL ALTER TABLE [Vouchers] ADD [IsActive] bit NOT NULL CONSTRAINT [DF_Vouchers_IsActive] DEFAULT CAST(1 AS bit);
    IF COL_LENGTH('Vouchers', 'Quantity') IS NULL ALTER TABLE [Vouchers] ADD [Quantity] int NOT NULL CONSTRAINT [DF_Vouchers_Quantity] DEFAULT 0;
    IF COL_LENGTH('Vouchers', 'EligibleUserEmails') IS NULL ALTER TABLE [Vouchers] ADD [EligibleUserEmails] nvarchar(max) NULL;
    IF COL_LENGTH('Vouchers', 'RequiredCustomerRank') IS NULL ALTER TABLE [Vouchers] ADD [RequiredCustomerRank] nvarchar(max) NULL;
    IF COL_LENGTH('Vouchers', 'MinRewardPoints') IS NULL ALTER TABLE [Vouchers] ADD [MinRewardPoints] int NOT NULL CONSTRAINT [DF_Vouchers_MinRewardPoints] DEFAULT 0;
END

IF COL_LENGTH('Products', 'IsHot') IS NULL ALTER TABLE [Products] ADD [IsHot] bit NOT NULL CONSTRAINT [DF_Products_IsHot] DEFAULT CAST(0 AS bit);
IF COL_LENGTH('Products', 'IsVisible') IS NULL ALTER TABLE [Products] ADD [IsVisible] bit NOT NULL CONSTRAINT [DF_Products_IsVisible] DEFAULT CAST(1 AS bit);
IF COL_LENGTH('Products', 'SoldCount') IS NULL ALTER TABLE [Products] ADD [SoldCount] int NOT NULL CONSTRAINT [DF_Products_SoldCount] DEFAULT 0;
IF COL_LENGTH('Products', 'Stock') IS NULL ALTER TABLE [Products] ADD [Stock] int NOT NULL CONSTRAINT [DF_Products_Stock] DEFAULT 0;

IF COL_LENGTH('Orders', 'DiscountAmount') IS NULL ALTER TABLE [Orders] ADD [DiscountAmount] decimal(18,2) NOT NULL CONSTRAINT [DF_Orders_DiscountAmount] DEFAULT 0;
IF COL_LENGTH('Orders', 'VoucherCode') IS NULL ALTER TABLE [Orders] ADD [VoucherCode] nvarchar(max) NULL;

IF OBJECT_ID(N'[Transactions]', N'U') IS NOT NULL
BEGIN
    IF COL_LENGTH('Transactions', 'PaymentCode') IS NULL ALTER TABLE [Transactions] ADD [PaymentCode] nvarchar(100) NULL;
    IF COL_LENGTH('Transactions', 'SePayTransactionId') IS NULL ALTER TABLE [Transactions] ADD [SePayTransactionId] nvarchar(100) NULL;
    IF COL_LENGTH('Transactions', 'PendingOrderJson') IS NULL ALTER TABLE [Transactions] ADD [PendingOrderJson] nvarchar(max) NULL;
    IF COL_LENGTH('Transactions', 'PaidAt') IS NULL ALTER TABLE [Transactions] ADD [PaidAt] datetime2 NULL;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Transactions_PaymentCode' AND object_id = OBJECT_ID(N'[Transactions]'))
        EXEC(N'CREATE UNIQUE INDEX [IX_Transactions_PaymentCode] ON [Transactions] ([PaymentCode]) WHERE [PaymentCode] IS NOT NULL;');

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_Transactions_SePayTransactionId' AND object_id = OBJECT_ID(N'[Transactions]'))
        EXEC(N'CREATE UNIQUE INDEX [IX_Transactions_SePayTransactionId] ON [Transactions] ([SePayTransactionId]) WHERE [SePayTransactionId] IS NOT NULL;');
END

IF COL_LENGTH('AspNetUsers', 'Address1') IS NULL ALTER TABLE [AspNetUsers] ADD [Address1] nvarchar(max) NULL;
IF COL_LENGTH('AspNetUsers', 'Address2') IS NULL ALTER TABLE [AspNetUsers] ADD [Address2] nvarchar(max) NULL;
IF COL_LENGTH('AspNetUsers', 'BankAccountInfo') IS NULL ALTER TABLE [AspNetUsers] ADD [BankAccountInfo] nvarchar(max) NULL;
IF COL_LENGTH('AspNetUsers', 'CustomerRank') IS NULL ALTER TABLE [AspNetUsers] ADD [CustomerRank] nvarchar(max) NULL;
IF COL_LENGTH('AspNetUsers', 'RewardPoints') IS NULL ALTER TABLE [AspNetUsers] ADD [RewardPoints] int NOT NULL CONSTRAINT [DF_AspNetUsers_RewardPoints] DEFAULT 0;
IF COL_LENGTH('AspNetUsers', 'RoleName') IS NULL ALTER TABLE [AspNetUsers] ADD [RoleName] nvarchar(max) NULL;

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
END
ELSE
BEGIN
    IF COL_LENGTH('ChatMessages', 'SenderId') IS NULL ALTER TABLE [ChatMessages] ADD [SenderId] nvarchar(max) NULL;
    IF COL_LENGTH('ChatMessages', 'SenderName') IS NULL ALTER TABLE [ChatMessages] ADD [SenderName] nvarchar(max) NULL;
    IF COL_LENGTH('ChatMessages', 'Message') IS NULL ALTER TABLE [ChatMessages] ADD [Message] nvarchar(max) NOT NULL CONSTRAINT [DF_ChatMessages_Message] DEFAULT '';
    IF COL_LENGTH('ChatMessages', 'IsAdminReply') IS NULL ALTER TABLE [ChatMessages] ADD [IsAdminReply] bit NOT NULL CONSTRAINT [DF_ChatMessages_IsAdminReply] DEFAULT CAST(0 AS bit);
    IF COL_LENGTH('ChatMessages', 'Timestamp') IS NULL ALTER TABLE [ChatMessages] ADD [Timestamp] datetime2 NOT NULL CONSTRAINT [DF_ChatMessages_Timestamp] DEFAULT GETDATE();
    IF COL_LENGTH('ChatMessages', 'SessionId') IS NULL ALTER TABLE [ChatMessages] ADD [SessionId] nvarchar(max) NULL;
END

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
END
ELSE
BEGIN
    IF COL_LENGTH('ProductQuestions', 'ProductId') IS NULL ALTER TABLE [ProductQuestions] ADD [ProductId] int NOT NULL CONSTRAINT [DF_ProductQuestions_ProductId] DEFAULT 0;
    IF COL_LENGTH('ProductQuestions', 'UserEmail') IS NULL ALTER TABLE [ProductQuestions] ADD [UserEmail] nvarchar(max) NULL;
    IF COL_LENGTH('ProductQuestions', 'UserName') IS NULL ALTER TABLE [ProductQuestions] ADD [UserName] nvarchar(max) NULL;
    IF COL_LENGTH('ProductQuestions', 'QuestionText') IS NULL ALTER TABLE [ProductQuestions] ADD [QuestionText] nvarchar(max) NOT NULL CONSTRAINT [DF_ProductQuestions_QuestionText] DEFAULT '';
    IF COL_LENGTH('ProductQuestions', 'AnswerText') IS NULL ALTER TABLE [ProductQuestions] ADD [AnswerText] nvarchar(max) NULL;
    IF COL_LENGTH('ProductQuestions', 'CreatedAt') IS NULL ALTER TABLE [ProductQuestions] ADD [CreatedAt] datetime2 NOT NULL CONSTRAINT [DF_ProductQuestions_CreatedAt] DEFAULT GETDATE();
    IF COL_LENGTH('ProductQuestions', 'IsAnswered') IS NULL ALTER TABLE [ProductQuestions] ADD [IsAnswered] bit NOT NULL CONSTRAINT [DF_ProductQuestions_IsAnswered] DEFAULT CAST(0 AS bit);
END

IF OBJECT_ID(N'[ProductQuestions]', N'U') IS NOT NULL
AND NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'IX_ProductQuestions_ProductId' AND object_id = OBJECT_ID(N'[ProductQuestions]'))
CREATE INDEX [IX_ProductQuestions_ProductId] ON [ProductQuestions] ([ProductId]);

IF OBJECT_ID(N'[Vouchers]', N'U') IS NOT NULL
BEGIN
    UPDATE [Vouchers]
    SET [Code] = CONCAT('VOUCHER', [Id])
    WHERE [Code] IS NULL OR LTRIM(RTRIM([Code])) = '';

    UPDATE [Vouchers]
    SET [ExpiryDate] = DATEADD(month, 1, GETDATE())
    WHERE [ExpiryDate] < '2000-01-01';

    UPDATE [Vouchers]
    SET [Quantity] = 10
    WHERE [Quantity] < 0;

    EXEC(N'UPDATE [Vouchers] SET [EligibleUserEmails] = '''' WHERE [EligibleUserEmails] IS NULL;');
    EXEC(N'UPDATE [Vouchers] SET [RequiredCustomerRank] = '''' WHERE [RequiredCustomerRank] IS NULL;');
END
");
        }

        private async Task CreateAdminAccount(IServiceProvider serviceProvider)
        {
            var userManager = serviceProvider.GetRequiredService<UserManager<ManageUser>>();
            var roleManager = serviceProvider.GetRequiredService<RoleManager<IdentityRole>>();

            string adminEmail = "admin@admin.com";
            string adminPassword = "Admin@123";

            foreach (var roleName in new[] { "Admin", "Customer", "WarehouseStaff" })
            {
                var roleExist = await roleManager.FindByNameAsync(roleName);
                if (roleExist == null)
                {
                    await roleManager.CreateAsync(new IdentityRole(roleName));
                }
            }

            var adminUser = await userManager.FindByEmailAsync(adminEmail);
            if (adminUser == null)
            {
                adminUser = new ManageUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    DisPlayName = "Admin",
                    RoleName = "Admin",
                    EmailConfirmed = true
                };

                var result = await userManager.CreateAsync(adminUser, adminPassword);
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(adminUser, "Admin");
                }
            }
            else
            {
                adminUser.UserName = adminEmail;
                adminUser.Email = adminEmail;
                adminUser.EmailConfirmed = true;
                adminUser.RoleName = "Admin";
                adminUser.DisPlayName = string.IsNullOrWhiteSpace(adminUser.DisPlayName) ? "Admin" : adminUser.DisPlayName;
                await userManager.UpdateAsync(adminUser);

                if (!await userManager.CheckPasswordAsync(adminUser, adminPassword))
                {
                    var resetToken = await userManager.GeneratePasswordResetTokenAsync(adminUser);
                    await userManager.ResetPasswordAsync(adminUser, resetToken, adminPassword);
                }

                if (!await userManager.IsInRoleAsync(adminUser, "Admin"))
                {
                    await userManager.AddToRoleAsync(adminUser, "Admin");
                }
            }
        }

        private async Task SeedProductData(IServiceProvider serviceProvider)
        {
            var context = serviceProvider.GetRequiredService<ManageAppDbContext>();

            if (!context.Categories.Any())
            {
                var categories = new List<Category>
                {
                    new Category { Name = "Trái cây tươi" },
                    new Category { Name = "Rau quả hữu cơ" },
                    new Category { Name = "Nước ép trái cây" },
                    new Category { Name = "Trái cây sấy khô" }
                };
                await context.Categories.AddRangeAsync(categories);
                await context.SaveChangesAsync();
            }

            if (!context.Products.Any())
            {
                var traiCayId = context.Categories.FirstOrDefault(c => c.Name == "Trái cây tươi")?.Id ?? 1;
                var rauCuId = context.Categories.FirstOrDefault(c => c.Name == "Rau quả hữu cơ")?.Id ?? 2;
                var nuocEpId = context.Categories.FirstOrDefault(c => c.Name == "Nước ép trái cây")?.Id ?? 3;

                var products = new List<Product>
                {
                    new Product { Name = "Táo Mỹ Thượng Hạng", Description = "Táo nhập khẩu tươi ngon, giòn ngọt, mọng nước.", Price = 80000, iPrice = 80000, ImageUrl = "/images/product/product-1.jpg", CategoryId = traiCayId, Discount = 10, Rating = 5, Stock = 50, IsVisible = true, IsHot = true },
                    new Product { Name = "Chuối Già Nam Mỹ", Description = "Chuối sạch hữu cơ trồng tại nông trại chuẩn VietGAP.", Price = 30000, iPrice = 30000, ImageUrl = "/images/product/product-2.jpg", CategoryId = traiCayId, Discount = 0, Rating = 4.5, Stock = 80, IsVisible = true },
                    new Product { Name = "Ổi Nữ Hoàng", Description = "Ổi giòn ngọt, ít hạt, chứa lượng vitamin C cực cao.", Price = 25000, iPrice = 25000, ImageUrl = "/images/product/product-3.jpg", CategoryId = traiCayId, Discount = 5, Rating = 4, Stock = 60, IsVisible = true },
                    new Product { Name = "Rau Cải Bó Xôi Đà Lạt", Description = "Rau cải sạch, tươi ngon giao trong ngày.", Price = 35000, iPrice = 35000, ImageUrl = "/images/product/product-4.jpg", CategoryId = rauCuId, Discount = 0, Rating = 4.8, Stock = 45, IsVisible = true },
                    new Product { Name = "Cà Chua Bi Hữu Cơ", Description = "Cà chua bi ngọt lịm, thích hợp làm salad.", Price = 45000, iPrice = 45000, ImageUrl = "/images/product/product-5.jpg", CategoryId = rauCuId, Discount = 15, Rating = 4.7, Stock = 35, IsVisible = true, IsHot = true },
                    new Product { Name = "Nước Ép Cam Nguyên Chất", Description = "Ép mộc 100% từ cam sành, không thêm đường.", Price = 40000, iPrice = 40000, ImageUrl = "/images/product/product-6.jpg", CategoryId = nuocEpId, Discount = 0, Rating = 5, Stock = 70, IsVisible = true }
                };

                await context.Products.AddRangeAsync(products);
                await context.SaveChangesAsync();
            }
        }

        private async Task SeedVoucherData(IServiceProvider serviceProvider)
        {
            var context = serviceProvider.GetRequiredService<ManageAppDbContext>();

            if (!await context.Vouchers.AnyAsync(v => v.Code == "OGANI10"))
            {
                context.Vouchers.Add(new Voucher
                {
                    Code = "OGANI10",
                    DiscountPercent = 10,
                    DiscountAmount = 0,
                    MinOrderAmount = 0,
                    ExpiryDate = DateTime.Today.AddMonths(3),
                    IsActive = true,
                    Quantity = 100
                });
            }

            if (!await context.Vouchers.AnyAsync(v => v.Code == "FRESH50"))
            {
                context.Vouchers.Add(new Voucher
                {
                    Code = "FRESH50",
                    DiscountPercent = 0,
                    DiscountAmount = 50000,
                    MinOrderAmount = 300000,
                    ExpiryDate = DateTime.Today.AddMonths(3),
                    IsActive = true,
                    Quantity = 50
                });
            }

            await context.SaveChangesAsync();
        }

        private async Task BackfillProductVisibilityAndStock(IServiceProvider serviceProvider)
        {
            var context = serviceProvider.GetRequiredService<ManageAppDbContext>();
            var changed = false;

            var products = await context.Products.ToListAsync();
            foreach (var product in products)
            {
                if (!product.IsVisible)
                {
                    product.IsVisible = true;
                    changed = true;
                }

                if (product.Stock <= 0)
                {
                    product.Stock = 20;
                    changed = true;
                }
            }

            if (changed)
            {
                await context.SaveChangesAsync();
            }
        }
    }
}
