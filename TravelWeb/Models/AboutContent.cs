using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TravelWeb.Models
{
    [Table("AboutContents")]
    public class AboutContent
    {
        [Key]
        public int Id { get; set; }

        // Hero banner
        [StringLength(200)]
        public string? HeroTitle { get; set; } = "Về chúng tôi";

        [StringLength(400)]
        public string? HeroSubtitle { get; set; } = "Người bạn đồng hành tin cậy trên mọi cung đường";

        [StringLength(500)]
        public string? HeroImageUrl { get; set; }

        // Story (câu chuyện / ảnh nhóm)
        [StringLength(200)]
        public string? StoryTitle { get; set; } = "Câu chuyện của chúng tôi";

        public string? StoryContent { get; set; }

        [StringLength(500)]
        public string? StoryImageUrl { get; set; }

        // Stats
        [StringLength(20)]  public string? Stat1Value { get; set; } = "10+";
        [StringLength(80)]  public string? Stat1Label { get; set; } = "Năm kinh nghiệm";
        [StringLength(20)]  public string? Stat2Value { get; set; } = "100K+";
        [StringLength(80)]  public string? Stat2Label { get; set; } = "Khách hàng hài lòng";
        [StringLength(20)]  public string? Stat3Value { get; set; } = "500+";
        [StringLength(80)]  public string? Stat3Label { get; set; } = "Tour đa dạng";
        [StringLength(20)]  public string? Stat4Value { get; set; } = "50+";
        [StringLength(80)]  public string? Stat4Label { get; set; } = "Điểm đến";

        // Sứ mệnh / Tầm nhìn / Giá trị
        [StringLength(200)] public string? MissionTitle { get; set; } = "Sứ mệnh";
        public string? MissionContent { get; set; } = "Mang đến những trải nghiệm du lịch đáng nhớ, an toàn và chất lượng cho mọi khách hàng.";

        [StringLength(200)] public string? VisionTitle { get; set; } = "Tầm nhìn";
        public string? VisionContent { get; set; } = "Trở thành công ty du lịch số 1 Việt Nam về chất lượng dịch vụ và sự hài lòng của khách hàng.";

        [StringLength(200)] public string? ValuesTitle { get; set; } = "Giá trị cốt lõi";
        public string? ValuesContent { get; set; } = "Uy tín – Tận tâm – Chuyên nghiệp – Sáng tạo – Đồng hành cùng khách hàng.";

        // Team section
        [StringLength(200)] public string? TeamTitle { get; set; } = "Đội ngũ của chúng tôi";
        public string? TeamContent { get; set; }
        [StringLength(500)] public string? TeamImageUrl { get; set; }

        // Thông tin liên hệ phụ
        [StringLength(200)] public string? Address { get; set; } = "123 Nguyễn Huệ, Quận 1, TP. Hồ Chí Minh";
        [StringLength(50)]  public string? Phone { get; set; } = "1900 1234";
        [StringLength(100)] public string? Email { get; set; } = "info@vivuvietnam.vn";
        [StringLength(100)] public string? WorkingHours { get; set; } = "Thứ 2 – Thứ 7: 8:00 – 18:00";

        public DateTime UpdatedAt { get; set; } = DateTime.Now;
    }
}
