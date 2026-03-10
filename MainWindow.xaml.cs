﻿using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using NetworkSimulationAnimation.Models;

namespace NetworkSimulationAnimation;

/// <summary>
/// Interaction logic for MainWindow.xaml
/// </summary>
public partial class MainWindow : Window
{
    private sealed class NodeClipboardData
    {
        public string Name { get; set; }
        public string ComponentType { get; set; }
        public Brush Color { get; set; }
        public double X { get; set; }
        public double Y { get; set; }
        public double VisualWidth { get; set; }
        public double VisualHeight { get; set; }
    }

    private sealed class LinkClipboardData
    {
        public int SourceIndex { get; set; }
        public int DestinationIndex { get; set; }
        public string Type { get; set; }
        public bool HasArrow { get; set; }
        public string StrokeHex { get; set; }
        public double Thickness { get; set; }
        public Brush Color { get; set; }
    }

    private const double CoordinateScale = 5.0;
    private const double MajorUnit = 20.0;
    private const double MinorUnit = 4.0;

    private NetworkSimulation simulation;
    private DispatcherTimer timer;
    private readonly Random random = new Random();
    private bool isAddingNode = false;
    private bool isAddingLink = false;
    private bool isBoxSelecting = false;
    private Node selectedNode = null;
    private Node activeNode = null;
    private Node linkSourceNode = null;
    private Point boxSelectStart;
    private Point lastMouseCanvasPoint = new Point(40, 40);
    private Point dragStartPoint;
    private Rectangle? selectionRectangle;
    private readonly List<Node> selectedNodes = new List<Node>();
    private List<NodeClipboardData> clipboardNodes = new List<NodeClipboardData>();
    private List<LinkClipboardData> clipboardLinks = new List<LinkClipboardData>();
    private bool clipboardFromCut = false;
    private string currentDeviceType = "";

    public MainWindow()
    {
        InitializeComponent();
        InitializeSimulation();
        InitializeTimer();
        InitializeEventHandlers();
        RenderRulers();
        UpdateAnalyticsPanel();
    }

    private void InitializeSimulation()
    {
        simulation = new NetworkSimulation();
        // 添加一些示例节点和链路
        Node node1 = simulation.AddNode("主机1", 100, 100);
        node1.Color = Brushes.Blue;
        node1.ComponentType = "host";
        Node node2 = simulation.AddNode("路由器1", 300, 100);
        node2.Color = Brushes.Gray;
        node2.ComponentType = "router";
        node2.VisualHeight = 72;
        Node node3 = simulation.AddNode("主机2", 200, 200);
        node3.Color = Brushes.Blue;
        node3.ComponentType = "host";
        simulation.AddLink(node1, node2);
        simulation.AddLink(node2, node3);
        simulation.AddLink(node3, node1);
    }

    private void InitializeTimer()
    {
        timer = new DispatcherTimer();
        timer.Interval = TimeSpan.FromMilliseconds(30);
        timer.Tick += Timer_Tick;
        timer.Start();
    }

    private void InitializeEventHandlers()
    {
        NewFileMenuItem.Click += NewFileMenuItem_Click;
        OpenFileMenuItem.Click += OpenFileMenuItem_Click;
        SaveFileMenuItem.Click += SaveFileMenuItem_Click;
        ClearFileMenuItem.Click += ClearFileMenuItem_Click;
        ExitFileMenuItem.Click += ExitFileMenuItem_Click;

        // 运行按钮点击事件
        RunButton.Click += RunButton_Click;
        CutButton.Click += CutButton_Click;
        CopyButton.Click += CopyButton_Click;
        PasteButton.Click += PasteButton_Click;
        DeleteButton.Click += DeleteButton_Click;

        // 画布鼠标事件
        SimulationCanvas.MouseLeftButtonDown += SimulationCanvas_MouseLeftButtonDown;
        SimulationCanvas.MouseMove += SimulationCanvas_MouseMove;
        SimulationCanvas.MouseLeftButtonUp += SimulationCanvas_MouseLeftButtonUp;
        SimulationCanvas.SizeChanged += SimulationCanvas_SizeChanged;
        SimulationCanvas.AllowDrop = true;
        SimulationCanvas.DragOver += SimulationCanvas_DragOver;
        SimulationCanvas.Drop += SimulationCanvas_Drop;

        // 设备按钮点击事件
        HostButton.Click += DeviceButton_Click;
        RouterButton.Click += DeviceButton_Click;
        LinkButton.Click += LinkButton_Click;
        ApplyNodePropertyButton.Click += ApplyNodePropertyButton_Click;
        HostButton.PreviewMouseLeftButtonDown += DeviceButton_PreviewMouseLeftButtonDown;
        RouterButton.PreviewMouseLeftButtonDown += DeviceButton_PreviewMouseLeftButtonDown;
        HostButton.PreviewMouseMove += DeviceButton_PreviewMouseMove;
        RouterButton.PreviewMouseMove += DeviceButton_PreviewMouseMove;

        PreviewKeyDown += MainWindow_PreviewKeyDown;
    }

    private void DeviceButton_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        dragStartPoint = e.GetPosition(null);
    }

    private void DeviceButton_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var current = e.GetPosition(null);
        if (Math.Abs(current.X - dragStartPoint.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(current.Y - dragStartPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        if (sender is Button button)
        {
            DragDrop.DoDragDrop(button, button.Content?.ToString() ?? string.Empty, DragDropEffects.Copy);
        }
    }

    private void SimulationCanvas_DragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.StringFormat))
        {
            e.Effects = DragDropEffects.Copy;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }

        e.Handled = true;
    }

    private void SimulationCanvas_Drop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.StringFormat))
        {
            return;
        }

        var deviceType = (e.Data.GetData(DataFormats.StringFormat) as string)?.Trim();
        if (string.IsNullOrWhiteSpace(deviceType))
        {
            return;
        }

        var point = e.GetPosition(SimulationCanvas);
        lastMouseCanvasPoint = point;
        AddNodeAt(point.X, point.Y, deviceType);
    }

    private void MainWindow_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is TextBox)
        {
            return;
        }

        if (e.Key == Key.Delete)
        {
            DeleteButton_Click(this, new RoutedEventArgs());
            e.Handled = true;
            return;
        }

        if (Keyboard.Modifiers == ModifierKeys.Control)
        {
            if (e.Key == Key.C)
            {
                CopyButton_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (e.Key == Key.X)
            {
                CutButton_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
            else if (e.Key == Key.V)
            {
                PasteButton_Click(this, new RoutedEventArgs());
                e.Handled = true;
            }
        }
    }

    private void NewFileMenuItem_Click(object sender, RoutedEventArgs e)
    {
        simulation.StopSimulation();
        simulation = new NetworkSimulation();
        selectedNodes.Clear();
        activeNode = null;
        selectedNode = null;
        linkSourceNode = null;
        RenderCanvas();
        RenderRulers();
        UpdatePropertyPanel(null);
        UpdateAnalyticsPanel();
        StatusText.Text = "已新建空白拓扑";
    }

    private void ClearFileMenuItem_Click(object sender, RoutedEventArgs e)
    {
        simulation.Nodes.Clear();
        simulation.Links.Clear();
        simulation.Packets.Clear();
        selectedNodes.Clear();
        simulation.TotalPackets = 0;
        simulation.DeliveredPackets = 0;
        simulation.LostPackets = 0;
        activeNode = null;
        selectedNode = null;
        linkSourceNode = null;
        RenderCanvas();
        UpdatePropertyPanel(null);
        UpdateAnalyticsPanel();
        StatusText.Text = "画布已清空";
    }

    private void OpenFileMenuItem_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Filter = "XML 文件 (*.xml)|*.xml|所有文件 (*.*)|*.*",
            Title = "打开 FastSim 拓扑文件"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            LoadTopologyFromXml(dialog.FileName);
            StatusText.Text = $"已打开: {System.IO.Path.GetFileName(dialog.FileName)}";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"打开失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void SaveFileMenuItem_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "XML 文件 (*.xml)|*.xml",
            Title = "保存 FastSim 拓扑文件",
            FileName = "topology.xml"
        };

        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            SaveTopologyToXml(dialog.FileName);
            StatusText.Text = $"已保存: {System.IO.Path.GetFileName(dialog.FileName)}";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"保存失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ExitFileMenuItem_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void DeleteButton_Click(object sender, RoutedEventArgs e)
    {
        var targets = GetCurrentSelection();
        if (targets.Count == 0)
        {
            StatusText.Text = "请先选择需要删除的节点";
            return;
        }

        foreach (var node in targets)
        {
            simulation.RemoveNode(node);
        }

        selectedNodes.Clear();
        activeNode = null;
        selectedNode = null;
        linkSourceNode = null;

        UpdatePropertyPanel(null);
        UpdateAnalyticsPanel();
        RenderCanvas();
        StatusText.Text = $"已删除 {targets.Count} 个节点";
    }

    private void CutButton_Click(object sender, RoutedEventArgs e)
    {
        var targets = GetCurrentSelection();
        if (targets.Count == 0)
        {
            StatusText.Text = "请先选择需要剪切的节点";
            return;
        }

        BuildClipboardFromSelection(targets);
        clipboardFromCut = true;

        foreach (var node in targets)
        {
            simulation.RemoveNode(node);
        }

        selectedNodes.Clear();
        activeNode = null;
        selectedNode = null;
        linkSourceNode = null;
        UpdatePropertyPanel(null);
        UpdateAnalyticsPanel();
        RenderCanvas();
        StatusText.Text = $"已剪切 {targets.Count} 个节点";
    }

    private void CopyButton_Click(object sender, RoutedEventArgs e)
    {
        var targets = GetCurrentSelection();
        if (targets.Count == 0)
        {
            StatusText.Text = "请先选择需要复制的节点";
            return;
        }

        BuildClipboardFromSelection(targets);
        clipboardFromCut = false;
        StatusText.Text = $"已复制 {targets.Count} 个节点";
    }

    private void PasteButton_Click(object sender, RoutedEventArgs e)
    {
        if (clipboardNodes.Count == 0)
        {
            StatusText.Text = "剪贴板为空";
            return;
        }
        var currentMouse = Mouse.GetPosition(SimulationCanvas);
        lastMouseCanvasPoint = currentMouse;

        var referenceX = clipboardNodes[0].X;
        var referenceY = clipboardNodes[0].Y;
        var deltaX = lastMouseCanvasPoint.X - referenceX;
        var deltaY = lastMouseCanvasPoint.Y - referenceY;

        var pastedNodes = new List<Node>();
        var nodeMap = new Dictionary<int, Node>();
        for (var i = 0; i < clipboardNodes.Count; i++)
        {
            var source = clipboardNodes[i];
            var baseName = source.ComponentType == "router" ? "路由器" : "主机";
            var newName = clipboardFromCut ? source.Name : $"{baseName}{simulation.Nodes.Count + 1}";

            var node = simulation.AddNode(newName, source.X + deltaX, source.Y + deltaY);
            node.ComponentType = source.ComponentType;
            node.Color = source.Color;
            node.VisualWidth = source.VisualWidth;
            node.VisualHeight = source.VisualHeight;
            pastedNodes.Add(node);
            nodeMap[i] = node;
        }

        foreach (var linkData in clipboardLinks)
        {
            if (!nodeMap.TryGetValue(linkData.SourceIndex, out var sourceNode) ||
                !nodeMap.TryGetValue(linkData.DestinationIndex, out var destinationNode))
            {
                continue;
            }

            var link = simulation.AddLink(sourceNode, destinationNode);
            link.Type = linkData.Type;
            link.HasArrow = linkData.HasArrow;
            link.StrokeHex = linkData.StrokeHex;
            link.Thickness = linkData.Thickness;
            link.Color = linkData.Color;
        }

        selectedNodes.Clear();
        selectedNodes.AddRange(pastedNodes);
        activeNode = pastedNodes.Count > 0 ? pastedNodes[0] : null;
        selectedNode = null;
        UpdatePropertyPanel(activeNode);
        UpdateAnalyticsPanel();
        RenderCanvas();
        StatusText.Text = clipboardFromCut
            ? $"已粘贴（剪切）{pastedNodes.Count} 个节点"
            : $"已粘贴（复制）{pastedNodes.Count} 个节点";

        if (clipboardFromCut)
        {
            clipboardNodes.Clear();
            clipboardLinks.Clear();
            clipboardFromCut = false;
        }
    }

    private List<Node> GetCurrentSelection()
    {
        if (selectedNodes.Count > 0)
        {
            return new List<Node>(selectedNodes);
        }

        return activeNode != null ? new List<Node> { activeNode } : new List<Node>();
    }

    private void BuildClipboardFromSelection(List<Node> targets)
    {
        clipboardNodes.Clear();
        clipboardLinks.Clear();

        var indexMap = new Dictionary<Node, int>();
        for (var i = 0; i < targets.Count; i++)
        {
            var node = targets[i];
            indexMap[node] = i;
            clipboardNodes.Add(new NodeClipboardData
            {
                Name = node.Name,
                ComponentType = node.ComponentType,
                Color = node.Color,
                X = node.X,
                Y = node.Y,
                VisualWidth = node.VisualWidth,
                VisualHeight = node.VisualHeight
            });
        }

        foreach (var link in simulation.Links)
        {
            if (!indexMap.TryGetValue(link.Source, out var sourceIndex) ||
                !indexMap.TryGetValue(link.Destination, out var destinationIndex))
            {
                continue;
            }

            clipboardLinks.Add(new LinkClipboardData
            {
                SourceIndex = sourceIndex,
                DestinationIndex = destinationIndex,
                Type = link.Type,
                HasArrow = link.HasArrow,
                StrokeHex = link.StrokeHex,
                Thickness = link.Thickness,
                Color = link.Color
            });
        }
    }

    private void LoadTopologyFromXml(string filePath)
    {
        var doc = XDocument.Load(filePath);
        var root = doc.Root ?? throw new InvalidOperationException("XML 缺少 Root 节点。");

        simulation = new NetworkSimulation();
        activeNode = null;
        selectedNode = null;
        linkSourceNode = null;

        var nodeMap = new Dictionary<Guid, Node>();
        var designerItems = root.Element("DesignerItems")?.Elements("DesignerItem") ?? Enumerable.Empty<XElement>();
        foreach (var item in designerItems)
        {
            var componentType = (item.Element("ComponentType")?.Value ?? string.Empty).Trim().ToLowerInvariant();
            if (componentType != "host" && componentType != "router")
            {
                continue;
            }

            var left = ParseDouble(item.Element("Left")?.Value);
            var top = ParseDouble(item.Element("Top")?.Value);
            var width = ParseDouble(item.Element("Width")?.Value, 57);
            var height = ParseDouble(item.Element("Height")?.Value, componentType == "router" ? 72 : 62);
            var displayName = item.Element("DisplayName")?.Value?.Trim();
            if (string.IsNullOrWhiteSpace(displayName))
            {
                displayName = componentType == "router" ? "路由器" : "主机";
            }

            var node = simulation.AddNode(displayName, left + width / 2, top + height / 2);
            node.ComponentType = componentType;
            node.VisualWidth = width;
            node.VisualHeight = height;
            node.Color = componentType == "router" ? Brushes.Gray : Brushes.Blue;

            if (Guid.TryParse(item.Element("ID")?.Value, out var nodeId))
            {
                node.DesignerId = nodeId;
                nodeMap[nodeId] = node;
            }
        }

        var connections = root.Element("Connections")?.Elements("Connection") ?? Enumerable.Empty<XElement>();
        foreach (var connection in connections)
        {
            if (!Guid.TryParse(connection.Element("SourceID")?.Value, out var sourceId) ||
                !Guid.TryParse(connection.Element("SinkID")?.Value, out var sinkId))
            {
                continue;
            }

            if (!nodeMap.TryGetValue(sourceId, out var sourceNode) || !nodeMap.TryGetValue(sinkId, out var sinkNode))
            {
                continue;
            }

            var link = simulation.AddLink(sourceNode, sinkNode);
            link.Type = connection.Element("Type")?.Value ?? "type1";
            link.HasArrow = bool.TryParse(connection.Element("HasArrow")?.Value, out var hasArrow) && hasArrow;
            link.Thickness = ParseDouble(connection.Element("LineThickness")?.Value, 2);
            link.StrokeHex = connection.Element("Stroke")?.Value ?? "#FF696969";

            var brush = TryParseBrush(link.StrokeHex);
            if (brush != null)
            {
                link.Color = brush;
            }
        }

        RenderCanvas();
        RenderRulers();
        UpdatePropertyPanel(null);
        UpdateAnalyticsPanel();
    }

    private void SaveTopologyToXml(string filePath)
    {
        var root = new XElement("Root");
        var designerItems = new XElement("DesignerItems");
        var itemIndex = 1;

        foreach (var node in simulation.Nodes)
        {
            var width = node.VisualWidth <= 0 ? 57 : node.VisualWidth;
            var height = node.VisualHeight <= 0 ? (node.ComponentType == "router" ? 72 : 62) : node.VisualHeight;
            var left = node.X - width / 2;
            var top = node.Y - height / 2;
            var componentType = string.IsNullOrWhiteSpace(node.ComponentType)
                ? (node.Name.Contains("路由器") ? "router" : "host")
                : node.ComponentType;
            var baseName = componentType;
            var contentXaml = $"<StackPanel Tag=\"{componentType}\" Width=\"{width:0}\" Height=\"{height:0}\" HorizontalAlignment=\"Center\" xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\"><Image Source=\"pack://application:,,,/fastsim;component/Resources/Images/{componentType}.png\" Stretch=\"Fill\" Width=\"{width:0}\" Height=\"{(componentType == "router" ? 57 : 47)}\" IsHitTestVisible=\"True\" /><TextBlock Text=\"{node.Name}\" FontSize=\"12\" HorizontalAlignment=\"Center\" /></StackPanel>";

            designerItems.Add(new XElement("DesignerItem",
                new XElement("Left", left.ToString(CultureInfo.InvariantCulture)),
                new XElement("Top", top.ToString(CultureInfo.InvariantCulture)),
                new XElement("Width", width.ToString(CultureInfo.InvariantCulture)),
                new XElement("Height", height.ToString(CultureInfo.InvariantCulture)),
                new XElement("ID", node.DesignerId == Guid.Empty ? Guid.NewGuid() : node.DesignerId),
                new XElement("zIndex", 100),
                new XElement("IsGroup", "false"),
                new XElement("ParentID", "00000000-0000-0000-0000-000000000000"),
                new XElement("ComponentType", componentType),
                new XElement("DisplayName", node.Name),
                new XElement("BaseName", baseName),
                new XElement("ItemNumber", itemIndex++),
                new XElement("Content", contentXaml)));
        }

        var connections = new XElement("Connections");
        foreach (var link in simulation.Links)
        {
            connections.Add(new XElement("Connection",
                new XElement("SourceID", link.Source.DesignerId),
                new XElement("SinkID", link.Destination.DesignerId),
                new XElement("SourceConnectorName", "Right"),
                new XElement("SinkConnectorName", "Right"),
                new XElement("zIndex", 0),
                new XElement("Type", link.Type),
                new XElement("HasArrow", link.HasArrow ? "true" : "false"),
                new XElement("LineThickness", link.Thickness.ToString(CultureInfo.InvariantCulture)),
                new XElement("Stroke", link.StrokeHex),
                new XElement("SourceArrowSymbol", "None"),
                new XElement("SinkArrowSymbol", "Arrow"),
                new XElement("Capacity", 1),
                new XElement("Delay", 0.001),
                new XElement("DropRate", 0),
                new XElement("DataRate", 0.001),
                new XElement("ArrivalRate", 0),
                new XElement("Demand", 1),
                new XElement("TotalPackets", simulation.TotalPackets)));
        }

        root.Add(designerItems);
        root.Add(connections);
        root.Add(new XElement("CanvasSettings",
            new XAttribute("LogicalWidthPx", SimulationCanvas.ActualWidth.ToString(CultureInfo.InvariantCulture)),
            new XAttribute("LogicalHeightPx", SimulationCanvas.ActualHeight.ToString(CultureInfo.InvariantCulture))));

        var doc = new XDocument(new XDeclaration("1.0", "utf-8", null), root);
        doc.Save(filePath);
    }

    private static double ParseDouble(string value, double fallback = 0)
    {
        return double.TryParse(value, NumberStyles.Any, CultureInfo.InvariantCulture, out var result)
            ? result
            : fallback;
    }

    private static Brush TryParseBrush(string color)
    {
        try
        {
            return (Brush)new BrushConverter().ConvertFromString(color);
        }
        catch
        {
            return null;
        }
    }

    private void SimulationCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        RenderRulers();
    }

    private void DeviceButton_Click(object sender, RoutedEventArgs e)
    {
        var button = sender as Button;
        currentDeviceType = button.Content.ToString();
        isAddingNode = true;
        isAddingLink = false;
        linkSourceNode = null;
        StatusText.Text = $"点击画布添加{currentDeviceType}";
    }

    private void LinkButton_Click(object sender, RoutedEventArgs e)
    {
        isAddingNode = false;
        isAddingLink = true;
        linkSourceNode = null;
        StatusText.Text = "连线模式：请先选择源节点，再选择目标节点";
    }

    private void RunButton_Click(object sender, RoutedEventArgs e)
    {
        if (!simulation.IsRunning)
        {
            simulation.StartSimulation();
            StatusText.Text = "仿真已开始";
        }
        else
        {
            simulation.StopSimulation();
            StatusText.Text = "仿真已停止";
            UpdateAnalyticsPanel();
        }
    }

    private void SimulationCanvas_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var point = e.GetPosition(SimulationCanvas);
        lastMouseCanvasPoint = point;

        if (isAddingNode)
        {
            AddNodeAt(point.X, point.Y, currentDeviceType);
        }
        else if (isAddingLink)
        {
            var node = GetNodeAt(point);
            if (node != null)
            {
                if (linkSourceNode == null)
                {
                    linkSourceNode = node;
                    StatusText.Text = "选择目标节点";
                }
                else if (linkSourceNode != node)
                {
                    AddLinkBetween(linkSourceNode, node);
                    linkSourceNode = null;
                    StatusText.Text = "链路添加成功";
                }
            }
        }
        else
        {
            // 选择节点或链路
            var node = GetNodeAt(point);
            if (node != null)
            {
                selectedNodes.Clear();
                selectedNodes.Add(node);
                selectedNode = node;
                activeNode = node;
                UpdatePropertyPanel(node);
                StatusText.Text = $"选中节点: {node.Name}";
            }
            else
            {
                selectedNodes.Clear();
                activeNode = null;
                selectedNode = null;
                UpdatePropertyPanel(null);

                // 空白区域开始框选
                isBoxSelecting = true;
                boxSelectStart = point;
                selectionRectangle = new Rectangle
                {
                    Stroke = Brushes.DeepSkyBlue,
                    StrokeThickness = 2.5,
                    Fill = new SolidColorBrush(Color.FromArgb(25, 30, 144, 255))
                };
                Canvas.SetLeft(selectionRectangle, point.X);
                Canvas.SetTop(selectionRectangle, point.Y);
                selectionRectangle.Width = 0;
                selectionRectangle.Height = 0;
                SimulationCanvas.Children.Add(selectionRectangle);
            }
        }
    }

    private void SimulationCanvas_MouseMove(object sender, MouseEventArgs e)
    {
        var point = e.GetPosition(SimulationCanvas);
        lastMouseCanvasPoint = point;

        if (isAddingLink && linkSourceNode != null)
        {
            StatusText.Text = $"连线中... 目标点 X: {point.X / CoordinateScale:F1}, Y: {point.Y / CoordinateScale:F1}";
            RenderCanvas();
            return;
        }

        if (isBoxSelecting && selectionRectangle != null && e.LeftButton == MouseButtonState.Pressed)
        {
            var left = Math.Min(boxSelectStart.X, point.X);
            var top = Math.Min(boxSelectStart.Y, point.Y);
            var width = Math.Abs(point.X - boxSelectStart.X);
            var height = Math.Abs(point.Y - boxSelectStart.Y);

            Canvas.SetLeft(selectionRectangle, left);
            Canvas.SetTop(selectionRectangle, top);
            selectionRectangle.Width = width;
            selectionRectangle.Height = height;
        }
        else if (selectedNode != null && e.LeftButton == MouseButtonState.Pressed)
        {
            selectedNode.X = point.X;
            selectedNode.Y = point.Y;
            selectedNode.TargetX = point.X;
            selectedNode.TargetY = point.Y;
            selectedNode.IsMoving = false;
            UpdatePropertyPanel(selectedNode);
        }
        else
        {
            // 更新状态栏显示鼠标位置
            StatusText.Text = $"X: {point.X / CoordinateScale:F1}, Y: {point.Y / CoordinateScale:F1}";
        }
    }

    private void SimulationCanvas_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (isBoxSelecting)
        {
            CompleteBoxSelection(e.GetPosition(SimulationCanvas));
        }
        selectedNode = null;
    }

    private void CompleteBoxSelection(Point endPoint)
    {
        var left = Math.Min(boxSelectStart.X, endPoint.X);
        var top = Math.Min(boxSelectStart.Y, endPoint.Y);
        var right = Math.Max(boxSelectStart.X, endPoint.X);
        var bottom = Math.Max(boxSelectStart.Y, endPoint.Y);

        selectedNodes.Clear();
        foreach (var node in simulation.Nodes)
        {
            if (node.X >= left && node.X <= right && node.Y >= top && node.Y <= bottom)
            {
                selectedNodes.Add(node);
            }
        }

        if (selectedNodes.Count > 0)
        {
            activeNode = selectedNodes[0];
            UpdatePropertyPanel(activeNode);
            StatusText.Text = $"框选节点数量: {selectedNodes.Count}";
        }
        else
        {
            activeNode = null;
            UpdatePropertyPanel(null);
            StatusText.Text = "未框选到节点";
        }

        if (selectionRectangle != null)
        {
            SimulationCanvas.Children.Remove(selectionRectangle);
            selectionRectangle = null;
        }

        isBoxSelecting = false;
    }

    private void AddNodeAt(double x, double y, string deviceType)
    {
        string nodeName = $"{deviceType}{simulation.Nodes.Count + 1}";
        Node node = simulation.AddNode(nodeName, x, y);
        // 根据设备类型设置不同的颜色
        if (deviceType == "主机")
        {
            node.Color = Brushes.Blue;
            node.ComponentType = "host";
            node.VisualWidth = 57;
            node.VisualHeight = 62;
        }
        else if (deviceType == "路由器")
        {
            node.Color = Brushes.Gray;
            node.ComponentType = "router";
            node.VisualWidth = 57;
            node.VisualHeight = 72;
        }
        StatusText.Text = $"{deviceType} {nodeName} 添加成功";
        activeNode = node;
        UpdatePropertyPanel(node);
        UpdateAnalyticsPanel();
    }

    private void AddLinkBetween(Node source, Node destination)
    {
        simulation.AddLink(source, destination);
        UpdateAnalyticsPanel();
    }

    private Node GetNodeAt(Point point)
    {
        foreach (var node in simulation.Nodes)
        {
            double distance = Math.Sqrt(Math.Pow(point.X - node.X, 2) + Math.Pow(point.Y - node.Y, 2));
            if (distance <= node.Radius)
            {
                return node;
            }
        }
        return null;
    }

    private void UpdatePropertyPanel(Node node)
    {
        if (node == null)
        {
            NodeNameTextBox.Text = string.Empty;
            NodeXTextBox.Text = string.Empty;
            NodeYTextBox.Text = string.Empty;
            return;
        }

        NodeNameTextBox.Text = node.Name;
        NodeXTextBox.Text = (node.X / CoordinateScale).ToString("F1");
        NodeYTextBox.Text = (node.Y / CoordinateScale).ToString("F1");
    }

    private void ApplyNodePropertyButton_Click(object sender, RoutedEventArgs e)
    {
        if (activeNode == null)
        {
            StatusText.Text = "请先在画布中选择一个节点";
            return;
        }

        if (!string.IsNullOrWhiteSpace(NodeNameTextBox.Text))
        {
            activeNode.Name = NodeNameTextBox.Text.Trim();
        }

        if (double.TryParse(NodeXTextBox.Text, out var x) && double.TryParse(NodeYTextBox.Text, out var y))
        {
            var xInCanvas = x * CoordinateScale;
            var yInCanvas = y * CoordinateScale;
            activeNode.X = xInCanvas;
            activeNode.Y = yInCanvas;
            activeNode.TargetX = xInCanvas;
            activeNode.TargetY = yInCanvas;
            activeNode.IsMoving = false;
        }

        StatusText.Text = $"已更新节点: {activeNode.Name}";
        UpdatePropertyPanel(activeNode);
    }

    private void RenderRulers()
    {
        XAxis.Children.Clear();
        YAxis.Children.Clear();

        var majorStep = MajorUnit * CoordinateScale;
        var minorStep = MinorUnit * CoordinateScale;

        var xBaseLine = new Line
        {
            X1 = 0,
            Y1 = 10,
            X2 = SimulationCanvas.ActualWidth,
            Y2 = 10,
            Stroke = Brushes.Gray,
            StrokeThickness = 1
        };
        XAxis.Children.Add(xBaseLine);

        for (double x = 0; x <= SimulationCanvas.ActualWidth; x += minorStep)
        {
            bool isMajor = Math.Abs(x % majorStep) < 0.1;
            XAxis.Children.Add(new Line
            {
                X1 = x,
                X2 = x,
                Y1 = 10,
                Y2 = isMajor ? 2 : 6,
                Stroke = Brushes.Gray,
                StrokeThickness = isMajor ? 1 : 0.8
            });

            if (isMajor)
            {
                var label = new TextBlock
                {
                    Text = ((int)Math.Round(x / CoordinateScale)).ToString(),
                    FontSize = 11,
                    Foreground = Brushes.Black
                };
                Canvas.SetLeft(label, x + 2);
                Canvas.SetTop(label, -1);
                XAxis.Children.Add(label);
            }
        }

        var yBaseLine = new Line
        {
            X1 = 20,
            Y1 = 0,
            X2 = 20,
            Y2 = SimulationCanvas.ActualHeight,
            Stroke = Brushes.Gray,
            StrokeThickness = 1
        };
        YAxis.Children.Add(yBaseLine);

        for (double y = 0; y <= SimulationCanvas.ActualHeight; y += minorStep)
        {
            bool isMajor = Math.Abs(y % majorStep) < 0.1;
            YAxis.Children.Add(new Line
            {
                X1 = 20,
                X2 = isMajor ? 2 : 12,
                Y1 = y,
                Y2 = y,
                Stroke = Brushes.Gray,
                StrokeThickness = isMajor ? 1 : 0.8
            });

            if (isMajor)
            {
                var label = new TextBlock
                {
                    Text = ((int)Math.Round(y / CoordinateScale)).ToString(),
                    FontSize = 11,
                    Foreground = Brushes.Black
                };
                Canvas.SetLeft(label, 0);
                Canvas.SetTop(label, y - 8);
                YAxis.Children.Add(label);
            }
        }
    }

    private void Timer_Tick(object sender, EventArgs e)
    {
        // 更新仿真状态
        simulation.Update();

        // 随机生成数据包
        if (simulation.IsRunning && simulation.Nodes.Count >= 2)
        {
            if (random.Next(100) < 5) // 5% 的概率生成数据包
            {
                int sourceIndex = random.Next(simulation.Nodes.Count);
                int destIndex = random.Next(simulation.Nodes.Count);
                if (sourceIndex != destIndex)
                {
                    simulation.GeneratePacket(simulation.Nodes[sourceIndex], simulation.Nodes[destIndex]);
                }
            }
        }

        // 渲染画布
        RenderCanvas();
        UpdateAnalyticsPanel();
    }

    private void UpdateAnalyticsPanel()
    {
        TotalPacketsText.Text = simulation.TotalPackets.ToString();
        DeliveredPacketsText.Text = simulation.DeliveredPackets.ToString();
        LostPacketsText.Text = simulation.LostPackets.ToString();
        LossRateText.Text = $"{simulation.GetPacketLossRate():F2}%";

        NodeStatsList.Items.Clear();
        foreach (var node in simulation.Nodes)
        {
            NodeStatsList.Items.Add($"{node.Name} | 发送: {node.SentPackets} | 接收: {node.ReceivedPackets}");
        }
    }

    private void RenderCanvas()
    {
        // 保存网格和坐标轴
        var children = SimulationCanvas.Children; 
        var gridRectangle = children.Count > 0 ? children[0] as Rectangle : null;
        var xAxis = children.Count > 1 ? children[1] as Canvas : null;
        var yAxis = children.Count > 2 ? children[2] as Canvas : null;
        var boxRect = selectionRectangle;

        SimulationCanvas.Children.Clear();

        // 重新添加网格和坐标轴
        if (gridRectangle != null) SimulationCanvas.Children.Add(gridRectangle);
        if (xAxis != null) SimulationCanvas.Children.Add(xAxis);
        if (yAxis != null) SimulationCanvas.Children.Add(yAxis);

        // 绘制链路
        foreach (var link in simulation.Links)
        {
            Line line = new Line
            {
                X1 = link.Source.X,
                Y1 = link.Source.Y,
                X2 = link.Destination.X,
                Y2 = link.Destination.Y,
                Stroke = link.Color,
                StrokeThickness = link.Thickness
            };
            SimulationCanvas.Children.Add(line);
        }

        // 连线模式下的鼠标跟随预览线
        if (isAddingLink && linkSourceNode != null)
        {
            var previewLine = new Line
            {
                X1 = linkSourceNode.X,
                Y1 = linkSourceNode.Y,
                X2 = lastMouseCanvasPoint.X,
                Y2 = lastMouseCanvasPoint.Y,
                Stroke = Brushes.OrangeRed,
                StrokeThickness = 2,
                StrokeDashArray = new DoubleCollection { 5, 3 }
            };
            SimulationCanvas.Children.Add(previewLine);
        }

        // 绘制数据包
        foreach (var packet in simulation.Packets)
        {
            Ellipse ellipse = new Ellipse
            {
                Width = packet.Radius * 2,
                Height = packet.Radius * 2,
                Fill = packet.Color
            };
            Canvas.SetLeft(ellipse, packet.X - packet.Radius);
            Canvas.SetTop(ellipse, packet.Y - packet.Radius);
            SimulationCanvas.Children.Add(ellipse);
        }

        // 绘制节点
        foreach (var node in simulation.Nodes)
        {
            Ellipse ellipse = new Ellipse
            {
                Width = node.Radius * 2,
                Height = node.Radius * 2,
                Fill = node.Color,
                Stroke = selectedNodes.Contains(node) ? Brushes.Orange : Brushes.Transparent,
                StrokeThickness = selectedNodes.Contains(node) ? 2 : 0
            };
            Canvas.SetLeft(ellipse, node.X - node.Radius);
            Canvas.SetTop(ellipse, node.Y - node.Radius);
            SimulationCanvas.Children.Add(ellipse);

            // 绘制节点名称
            TextBlock textBlock = new TextBlock
            {
                Text = node.Name,
                Foreground = Brushes.White,
                FontSize = 12,
                TextAlignment = TextAlignment.Center
            };

            textBlock.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var textSize = textBlock.DesiredSize;
            Canvas.SetLeft(textBlock, node.X - textSize.Width / 2);
            Canvas.SetTop(textBlock, node.Y - textSize.Height / 2);
            SimulationCanvas.Children.Add(textBlock);
        }

        if (boxRect != null && isBoxSelecting)
        {
            SimulationCanvas.Children.Add(boxRect);
        }
    }
}