using System.Windows.Media;

namespace NetworkSimulationAnimation.Models
{
    public class Link
    {
        public int Id { get; set; }
        public Node Source { get; set; }
        public Node Destination { get; set; }
        public double Bandwidth { get; set; } = 100; // Mbps
        public double Delay { get; set; } = 1; // ms
        public double LossRate { get; set; } = 0; // 0-1
        public bool IsActive { get; set; } = true;
        public string Type { get; set; } = "type1";
        public bool HasArrow { get; set; } = false;
        public string StrokeHex { get; set; } = "#FF696969";
        public Brush Color { get; set; } = Brushes.Black;
        public double Thickness { get; set; } = 2;

        public Link(int id, Node source, Node destination)
        {
            Id = id;
            Source = source;
            Destination = destination;
        }

        public void UpdateStatus()
        {
            // 可以根据链路状态更新颜色
            if (IsActive)
            {
                Color = Brushes.Black;
            }
            else
            {
                Color = Brushes.Gray;
            }
        }
    }
}