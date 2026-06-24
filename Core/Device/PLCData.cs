
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;


using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Communication.Core.Core
{

    public class PLCData : INotifyPropertyChanged
    {
        public int Index { get; set; }
        public string Module { get; set; }
        public string Item { get; set; }
        /// <summary>
        /// 可能会有多个地址，空格隔开
        /// </summary>
        public string Addr { get; set; }
        public string? Comment { get; set; }
        
        private string _data;
        public string Data 
        { 
            get => _data;
            set
            {
                if (_data != value)
                {
                    _data = value;
                    RaisePropertyChanged();
                }
            }
        }
        
        public string OldData { get; set; }
        
        public bool? HasWarn { get; set; }
        
        public bool IsChanged { get; set; } = false;

        
        public bool LogTrace { get; set; } = true;

        
        public bool IsChangedHandled { get; set; } = true;
        public double? Scale { get; set; }
        //数据类型  bool/uint16/short/int/hex/str  等等
        public string DataType { get; set; }

        /// <summary>
        /// 读写权限：R (只读), W (只写), RW (读写)
        /// 默认为空或 RW
        /// </summary>
        public string AccessRights { get; set; } = "RW";

        public string Unit { get; set; }
        public bool CanWrite { get; set; }
        public bool Hide { get; set; }

        //针对bool 结果的读写取反
        public bool? Reverse { get; set; }
        /// <summary>
        /// 0 不报警
        /// 1 是 仅仅消息
        /// 2 是消息加弹窗，
        /// 3 是中断
        /// 4 运行状态下弹出，非运行状态下消息
        /// 5 特例
        /// 6 报警之后自动确定
        /// 7 报警并禁用测序按钮
        /// </summary>
        public int? WarnType { get; set; }

        public int? WarnLevel { get; set; } = 0;

        
        public int? WarnRecord { get; set; } = 0;

        public string? MsgKey { get; set; }


        public string GetMsg()
        {
            string ret = Comment;
            if (!string.IsNullOrEmpty(MsgKey))
            {
                ret = MsgKey;
            }
            if (string.IsNullOrEmpty(ret))
                ret = Item;
            return ret;
        }

        #region Property Changed Event code

        public event PropertyChangedEventHandler? PropertyChanged;

        public void RaisePropertyChanged([CallerMemberName] string propertyName = "")
        {
            if (PropertyChanged == null) return;
            if (System.Windows.Application.Current != null && !System.Windows.Application.Current.Dispatcher.CheckAccess())
            {
                System.Windows.Application.Current.Dispatcher.BeginInvoke(new Action(() => PropertyChanged.Invoke(this, new PropertyChangedEventArgs(propertyName))));
            }
            else
            {
                PropertyChanged.Invoke(this, new PropertyChangedEventArgs(propertyName));
            }
        }

        #endregion
    }
}




