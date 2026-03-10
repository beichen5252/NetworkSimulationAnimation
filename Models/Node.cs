using System.Windows.Media;

namespace NetworkSimulationAnimation.Models
{
    public class Node
    {
        public int Id { get; set; }
        public Guid DesignerId { get; set; } = Guid.NewGuid();
        public string Name { get; set; }
        public string ComponentType { get; set; } = "host";
        public double X { get; set; }
        public double Y { get; set; }
        public double VisualWidth { get; set; } = 57;
        public double VisualHeight { get; set; } = 62;
        public double Radius { get; set; } = 20;
        public Brush Color { get; set; } = Brushes.Blue;
        public bool IsMoving { get; set; } = false;
        public double TargetX { get; set; }
        public double TargetY { get; set; }
        public double Speed { get; set; } = 5;
        public int PacketCount { get; set; } = 0;
        public int ReceivedPackets { get; set; } = 0;
        public int SentPackets { get; set; } = 0;

        public Node(int id, string name, double x, double y)
        {
            Id = id;
            Name = name;
            X = x;
            Y = y;
            TargetX = x;
            TargetY = y;
        }

        public void UpdatePosition()
        {
            if (IsMoving)
            {
                double dx = TargetX - X;
                double dy = TargetY - Y;
                double distance = Math.Sqrt(dx * dx + dy * dy);

                if (distance > Speed)
                {
                    double ratio = Speed / distance;
                    X += dx * ratio;
                    Y += dy * ratio;
                }
                else
                {
                    X = TargetX;
                    Y = TargetY;
                    IsMoving = false;
                }
            }
        }

        public void MoveTo(double targetX, double targetY)
        {
            TargetX = targetX;
            TargetY = targetY;
            IsMoving = true;
        }
    }
}