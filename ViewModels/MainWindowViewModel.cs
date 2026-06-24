using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Data;
using Communication.Core.Core;
using Communication.Core.Device.Interfaces;
using Prism.Commands;
using Prism.Mvvm;

namespace Communication.ViewModels
{
    public class MainWindowViewModel : BindableBase
    {
        private readonly IPlcManagerService _managerService;

        public ObservableCollection<IPlcDataService> Devices => _managerService.ConnectedPLCs;

        private IPlcDataService? _selectedDevice;
        public IPlcDataService? SelectedDevice
        {
            get => _selectedDevice;
            set
            {
                if (SetProperty(ref _selectedDevice, value))
                {
                    RaisePropertyChanged(nameof(IsDeviceSelected));
                    RaisePropertyChanged(nameof(EmptyStateVisibility));
                    RaisePropertyChanged(nameof(DetailVisibility));
                    RaisePropertyChanged(nameof(DeviceInfoText));
                    UpdateDeviceViews();
                    ClearWriteForm();
                }
            }
        }

        public bool IsDeviceSelected => SelectedDevice != null;
        public Visibility EmptyStateVisibility => IsDeviceSelected ? Visibility.Collapsed : Visibility.Visible;
        public Visibility DetailVisibility => IsDeviceSelected ? Visibility.Visible : Visibility.Collapsed;

        public string DeviceInfoText => SelectedDevice != null 
            ? $"IP 地址: {SelectedDevice.IP}  |  端口: {SelectedDevice.Port}  |  PLC CPU: {SelectedDevice.PLCCPU}" 
            : "";

        private string _searchText = string.Empty;
        public string SearchText
        {
            get => _searchText;
            set
            {
                if (SetProperty(ref _searchText, value))
                {
                    ParamView?.Refresh();
                }
            }
        }

        private ICollectionView? _paramView;
        public ICollectionView? ParamView
        {
            get => _paramView;
            set => SetProperty(ref _paramView, value);
        }

        private ICollectionView? _alarmView;
        public ICollectionView? AlarmView
        {
            get => _alarmView;
            set => SetProperty(ref _alarmView, value);
        }

        private PLCData? _selectedParam;
        public PLCData? SelectedParam
        {
            get => _selectedParam;
            set
            {
                if (SetProperty(ref _selectedParam, value))
                {
                    UpdateWriteForm();
                }
            }
        }

        private string _writeValue = string.Empty;
        public string WriteValue
        {
            get => _writeValue;
            set => SetProperty(ref _writeValue, value);
        }

        private string _writeTypeHint = "新值:";
        public string WriteTypeHint
        {
            get => _writeTypeHint;
            set => SetProperty(ref _writeTypeHint, value);
        }

        private string _writeRangeHint = string.Empty;
        public string WriteRangeHint
        {
            get => _writeRangeHint;
            set => SetProperty(ref _writeRangeHint, value);
        }

        private bool _canWrite;
        public bool CanWrite
        {
            get => _canWrite;
            set
            {
                if (SetProperty(ref _canWrite, value))
                {
                    WriteCommand.RaiseCanExecuteChanged();
                }
            }
        }

        public DelegateCommand WriteCommand { get; }

        public MainWindowViewModel(IPlcManagerService managerService)
        {
            _managerService = managerService;
            WriteCommand = new DelegateCommand(ExecuteWrite, () => CanWrite);
            
            // Subscribe to PropertyChanged of devices to update UI if PLCCPU changes dynamically
            foreach (var device in _managerService.ConnectedPLCs)
            {
                device.PropertyChanged += Device_PropertyChanged;
            }
            _managerService.ConnectedPLCs.CollectionChanged += (s, e) =>
            {
                if (e.NewItems != null)
                {
                    foreach (IPlcDataService device in e.NewItems)
                        device.PropertyChanged += Device_PropertyChanged;
                }
            };
        }

        private void Device_PropertyChanged(object? sender, PropertyChangedEventArgs e)
        {
            if (sender == SelectedDevice && e.PropertyName == "PLCCPU")
            {
                RaisePropertyChanged(nameof(DeviceInfoText));
            }
        }

        private void UpdateDeviceViews()
        {
            if (SelectedDevice == null)
            {
                ParamView = null;
                AlarmView = null;
                return;
            }

            var paramPoints = SelectedDevice.PLCDatas.Where(p => p.Module == "参数表").ToList();
            var alarmPoints = SelectedDevice.AlarmPoints.ToList();

            var pView = CollectionViewSource.GetDefaultView(paramPoints);
            pView.Filter = ParamFilter;
            ParamView = pView;

            SearchText = "";

            var aView = CollectionViewSource.GetDefaultView(alarmPoints);
            aView.SortDescriptions.Clear();
            aView.SortDescriptions.Add(new SortDescription("Data", ListSortDirection.Descending));

            if (aView is ICollectionViewLiveShaping liveView && liveView.CanChangeLiveSorting)
            {
                liveView.LiveSortingProperties.Clear();
                liveView.LiveSortingProperties.Add("Data");
                liveView.IsLiveSorting = true;
            }
            AlarmView = aView;
        }

        private bool ParamFilter(object item)
        {
            if (string.IsNullOrWhiteSpace(SearchText)) return true;

            if (item is not PLCData plcData) return false;

            string keyword = SearchText.ToLower();
            bool matchName = plcData.Item != null && plcData.Item.ToLower().Contains(keyword);
            bool matchAddr = plcData.Addr != null && plcData.Addr.ToLower().Contains(keyword);

            return matchName || matchAddr;
        }

        private void UpdateWriteForm()
        {
            if (SelectedParam == null)
            {
                ClearWriteForm();
                return;
            }

            WriteTypeHint = string.IsNullOrEmpty(SelectedParam.DataType) 
                ? "新值:" 
                : $"新值 (点位类型: {SelectedParam.DataType}):";

            bool canWrite = SelectedParam.AccessRights != "R";

            string dataType = SelectedParam.DataType?.ToLower() ?? "";
            double scale = SelectedParam.Scale ?? 1.0;
            string rangeHint = "";

            if (dataType == "int")
            {
                rangeHint = $"允许范围: {short.MinValue * scale} ~ {short.MaxValue * scale}";
            }
            else if (dataType == "dint")
            {
                rangeHint = $"允许范围: {int.MinValue * scale} ~ {int.MaxValue * scale}";
            }
            else if (dataType == "word")
            {
                rangeHint = $"允许范围: 0 ~ {ushort.MaxValue * scale}";
            }
            else if (dataType == "dword")
            {
                rangeHint = $"允许范围: 0 ~ {uint.MaxValue * scale}";
            }
            else if (dataType == "real")
            {
                rangeHint = "允许范围: 任意浮点数";
            }
            else if (dataType == "bit")
            {
                rangeHint = "允许范围: 1 / 0 (或 True / False)";
            }

            if (canWrite)
            {
                WriteValue = SelectedParam.Data ?? "";
                WriteRangeHint = rangeHint;
                CanWrite = true;
            }
            else
            {
                WriteValue = "只读点位，不可下发";
                WriteRangeHint = "";
                CanWrite = false;
            }
        }

        private void ClearWriteForm()
        {
            SelectedParam = null;
            WriteValue = string.Empty;
            WriteRangeHint = string.Empty;
            CanWrite = false;
        }

        private async void ExecuteWrite()
        {
            if (SelectedDevice == null || SelectedParam == null) return;

            if (!SelectedDevice.IsConnected)
            {
                MessageBox.Show("当前设备未连接，无法下发数据点！", "操作提示", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string inputVal = WriteValue.Trim();
            if (string.IsNullOrEmpty(inputVal))
            {
                MessageBox.Show("写入值不能为空。", "参数错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string dataType = SelectedParam.DataType?.ToLower() ?? "";
            double scale = SelectedParam.Scale ?? 1.0;
            bool isValidType = false;
            string typeErrorMsg = "";

            // Validation block (Same as before)
            if (dataType == "int")
            {
                if (double.TryParse(inputVal, out double inputDouble))
                {
                    if (inputDouble >= short.MinValue * scale && inputDouble <= short.MaxValue * scale) isValidType = true;
                    typeErrorMsg = $"范围应在 {short.MinValue * scale} 至 {short.MaxValue * scale} 之间";
                }
                else typeErrorMsg = "输入必须为数字";
            }
            else if (dataType == "dint")
            {
                if (double.TryParse(inputVal, out double inputDouble))
                {
                    if (inputDouble >= int.MinValue * scale && inputDouble <= int.MaxValue * scale) isValidType = true;
                    typeErrorMsg = $"范围应在 {int.MinValue * scale} 至 {int.MaxValue * scale} 之间";
                }
                else typeErrorMsg = "输入必须为数字";
            }
            else if (dataType == "word")
            {
                if (double.TryParse(inputVal, out double inputDouble))
                {
                    if (inputDouble >= 0 && inputDouble <= ushort.MaxValue * scale) isValidType = true;
                    typeErrorMsg = $"范围应在 0 至 {ushort.MaxValue * scale} 之间";
                }
                else typeErrorMsg = "输入必须为数字";
            }
            else if (dataType == "dword")
            {
                if (double.TryParse(inputVal, out double inputDouble))
                {
                    if (inputDouble >= 0 && inputDouble <= uint.MaxValue * scale) isValidType = true;
                    typeErrorMsg = $"范围应在 0 至 {uint.MaxValue * scale} 之间";
                }
                else typeErrorMsg = "输入必须为数字";
            }
            else if (dataType == "real")
            {
                isValidType = float.TryParse(inputVal, out _);
                typeErrorMsg = "必须为有效浮点数";
            }
            else if (dataType == "bit")
            {
                if (inputVal == "0") { inputVal = "False"; isValidType = true; }
                else if (inputVal == "1") { inputVal = "True"; isValidType = true; }
                else { isValidType = bool.TryParse(inputVal, out _); }
                typeErrorMsg = "必须为 True/False 或 1/0";
            }
            else
            {
                isValidType = true;
            }

            if (!isValidType)
            {
                MessageBox.Show($"参数值不规范：该点位类型为 {SelectedParam.DataType}，{typeErrorMsg}。", "数据类型错误", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                var tempData = new PLCData 
                {
                    Module = SelectedParam.Module,
                    Item = SelectedParam.Item,
                    Addr = SelectedParam.Addr,
                    DataType = SelectedParam.DataType,
                    Scale = SelectedParam.Scale,
                    Reverse = SelectedParam.Reverse,
                    Data = inputVal
                };

                var result = await SelectedDevice.SetDataAsync(tempData);
                if (!result.IsSuccess)
                {
                    MessageBox.Show($"下发数据失败: {result.ErrorMessage}", "写操作失败", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                MessageBox.Show($"点位 {SelectedParam.Item} ({SelectedParam.Addr}) 成功写入值: {inputVal}", "写入成功", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"下发数据失败: {ex.Message}", "写操作失败", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
