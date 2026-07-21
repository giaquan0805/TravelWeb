USE TravelWebDB;
GO

-- Bổ sung cột coupon cho bảng Bookings nếu chưa có
IF COL_LENGTH('Bookings', 'CouponCode') IS NULL
BEGIN
    ALTER TABLE Bookings ADD CouponCode NVARCHAR(50) NULL;
END
GO

IF COL_LENGTH('Bookings', 'DiscountAmount') IS NULL
BEGIN
    ALTER TABLE Bookings ADD DiscountAmount DECIMAL(12,2) NOT NULL CONSTRAINT DF_Bookings_DiscountAmount DEFAULT 0;
END
GO

-- Tạo bảng Promotions/Coupons
IF OBJECT_ID('Promotions', 'U') IS NULL
BEGIN
    CREATE TABLE Promotions (
        PromotionId INT PRIMARY KEY IDENTITY(1,1),
        Code NVARCHAR(50) NOT NULL UNIQUE,
        Title NVARCHAR(200) NOT NULL,
        Description NVARCHAR(MAX),
        DiscountPercent DECIMAL(5,2) DEFAULT 0,
        DiscountAmount DECIMAL(12,2) DEFAULT 0,
        MinOrderAmount DECIMAL(12,2) DEFAULT 0,
        StartDate DATETIME,
        EndDate DATETIME,
        UsageLimit INT,
        UsedCount INT DEFAULT 0,
        IsActive BIT DEFAULT 1,
        CreatedAt DATETIME DEFAULT GETDATE()
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM Promotions WHERE Code = N'SUMMER10')
BEGIN
    INSERT INTO Promotions (Code, Title, Description, DiscountPercent, DiscountAmount, MinOrderAmount, StartDate, EndDate, UsageLimit, IsActive)
    VALUES (N'SUMMER10', N'Ưu đãi hè 10%', N'Giảm 10% cho các tour mùa hè', 10, 0, 1000000, '2026-01-01', '2026-12-31', 500, 1);
END
GO

IF NOT EXISTS (SELECT 1 FROM Promotions WHERE Code = N'VIVU500')
BEGIN
    INSERT INTO Promotions (Code, Title, Description, DiscountPercent, DiscountAmount, MinOrderAmount, StartDate, EndDate, UsageLimit, IsActive)
    VALUES (N'VIVU500', N'Giảm 500.000đ', N'Áp dụng cho đơn từ 5 triệu', 0, 500000, 5000000, '2026-01-01', '2026-12-31', 200, 1);
END
GO

-- Tạo bảng Banners
IF OBJECT_ID('Banners', 'U') IS NULL
BEGIN
    CREATE TABLE Banners (
        BannerId INT PRIMARY KEY IDENTITY(1,1),
        Title NVARCHAR(200) NOT NULL,
        Subtitle NVARCHAR(300),
        ImageUrl NVARCHAR(255),
        LinkUrl NVARCHAR(255),
        ButtonText NVARCHAR(80),
        DisplayOrder INT DEFAULT 0,
        IsActive BIT DEFAULT 1,
        CreatedAt DATETIME DEFAULT GETDATE()
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM Banners)
BEGIN
    INSERT INTO Banners (Title, Subtitle, ImageUrl, LinkUrl, ButtonText, DisplayOrder, IsActive)
    VALUES (N'Khám phá Việt Nam cùng chúng tôi 🌏', N'Hành trình tuyệt vời bắt đầu từ đây - Đặt tour ngay hôm nay!', N'https://images.unsplash.com/photo-1528127269322-539801943592?w=1600', N'/Tour', N'Tìm tour ngay', 1, 1);
END
GO

PRINT N'✅ Đã cập nhật database cho các module Admin mới: Payments, Reviews, Promotions, Blogs, Banners, Contacts, Statistics.';
GO
