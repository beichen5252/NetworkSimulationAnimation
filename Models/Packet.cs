using System.Windows.Media;

namespace NetworkSimulationAnimation.Models
{
    public class Packet
    {
        public int Id { get; set; }
        public Node Source { get; set; }
        public Node Destination { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double Radius { get; set; } = 5;
        public Brush Color { get; set; } = Brushes.Red;
        public bool IsDelivered { get; set; } = false;
        public bool IsLost { get; set; } = false;
        public double Speed { get; set; } = 10;

        public Packet(int id, Node source, Node destination)
        {
            Id = id;
            Source = source;
            Destination = destination;
            X = source.X;
            Y = source.Y;
        }

        public void UpdatePosition()
        {
            if (!IsDelivered && !IsLost)
            {
                double dx = Destination.X - X;
                double dy = Destination.Y - Y;
                double distance = Math.Sqrt(dx * dx + dy * dy);

                if (distance > Speed)
                {
                    double ratio = Speed / distance;
                    X += dx * ratio;
                    Y += dy * ratio;
                }
                else
                {
                    IsDelivered = true;
                }
            }
        }
    }
}