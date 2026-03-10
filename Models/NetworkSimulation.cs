using System.Collections.Generic;

namespace NetworkSimulationAnimation.Models
{
    public class NetworkSimulation
    {
        public List<Node> Nodes { get; set; } = new List<Node>();
        public List<Link> Links { get; set; } = new List<Link>();
        public List<Packet> Packets { get; set; } = new List<Packet>();
        public bool IsRunning { get; set; } = false;
        public double SimulationSpeed { get; set; } = 1.0;
        public int NextNodeId { get; set; } = 1;
        public int NextLinkId { get; set; } = 1;
        public int NextPacketId { get; set; } = 1;
        public int TotalPackets { get; set; } = 0;
        public int DeliveredPackets { get; set; } = 0;
        public int LostPackets { get; set; } = 0;

        public Node AddNode(string name, double x, double y)
        {
            Node node = new Node(NextNodeId++, name, x, y);
            Nodes.Add(node);
            return node;
        }

        public Link AddLink(Node source, Node destination)
        {
            Link link = new Link(NextLinkId++, source, destination);
            Links.Add(link);
            return link;
        }

        public void RemoveNode(Node node)
        {
            // 先移除与该节点相关的链路
            Links.RemoveAll(link => link.Source == node || link.Destination == node);
            // 移除该节点
            Nodes.Remove(node);
        }

        public void RemoveLink(Link link)
        {
            Links.Remove(link);
        }

        public void StartSimulation()
        {
            IsRunning = true;
        }

        public void PauseSimulation()
        {
            IsRunning = false;
        }

        public void StopSimulation()
        {
            IsRunning = false;
            // 重置仿真状态
            Packets.Clear();
            TotalPackets = 0;
            DeliveredPackets = 0;
            LostPackets = 0;
            foreach (var node in Nodes)
            {
                node.PacketCount = 0;
                node.ReceivedPackets = 0;
                node.SentPackets = 0;
            }
        }

        public void Update()
        {
            if (!IsRunning) return;

            // 更新节点位置
            foreach (var node in Nodes)
            {
                node.UpdatePosition();
            }

            // 更新链路状态
            foreach (var link in Links)
            {
                link.UpdateStatus();
            }

            // 更新数据包位置
            foreach (var packet in Packets)
            {
                packet.UpdatePosition();
                if (packet.IsDelivered)
                {
                    packet.Destination.ReceivedPackets++;
                    DeliveredPackets++;
                }
                else if (packet.IsLost)
                {
                    LostPackets++;
                }
            }

            // 移除已完成的数据包
            Packets.RemoveAll(packet => packet.IsDelivered || packet.IsLost);
        }

        public void GeneratePacket(Node source, Node destination)
        {
            if (source != destination)
            {
                Packet packet = new Packet(NextPacketId++, source, destination);
                Packets.Add(packet);
                source.SentPackets++;
                TotalPackets++;
            }
        }

        public double GetPacketLossRate()
        {
            if (TotalPackets == 0) return 0;
            return (double)LostPackets / TotalPackets * 100;
        }
    }
}