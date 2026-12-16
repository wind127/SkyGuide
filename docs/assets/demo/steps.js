// Generated from SkyGuide's practice windows. See tests/SkyGuide.Eval/WebDemo.cs.
window.skyGuideSteps = {
  "export": {
    "goal": "把这张插画导出为 PNG",
    "title": "选择「导出」",
    "detail": "在这里打开格式和保存位置选项，保留原文件。",
    "buttons": [
      {
        "label": "导出",
        "next": "format",
        "rect": [
          0.851685,
          0.026534,
          0.122472,
          0.072968
        ]
      }
    ],
    "width": 1424,
    "height": 965
  },
  "format": {
    "goal": "把这张插画导出为 PNG",
    "title": "选择「PNG」",
    "detail": "先选目标格式，软件会据此显示对应的导出选项。",
    "buttons": [
      {
        "label": "PNG",
        "next": "confirm",
        "rect": [
          0.61236,
          0.358209,
          0.161798,
          0.07131
        ]
      },
      {
        "label": "JPG",
        "next": "correct",
        "rect": [
          0.785393,
          0.358209,
          0.161798,
          0.07131
        ]
      }
    ],
    "width": 1424,
    "height": 965
  },
  "correct": {
    "goal": "把这张插画导出为 PNG",
    "title": "请把 JPG 改为 PNG",
    "detail": "确认按钮上的格式与目标不同。先改选格式，再核对一次文件名。",
    "buttons": [
      {
        "label": "PNG",
        "next": "confirm",
        "rect": [
          0.61236,
          0.358209,
          0.161798,
          0.07131
        ]
      }
    ],
    "width": 1424,
    "height": 965
  },
  "confirm": {
    "goal": "把这张插画导出为 PNG",
    "title": "选择「导出为 PNG」",
    "detail": "格式已匹配。确认文件名与保存位置后完成导出。",
    "buttons": [
      {
        "label": "导出为 PNG",
        "next": "exported",
        "rect": [
          0.61236,
          0.538972,
          0.334831,
          0.091211
        ]
      },
      {
        "label": "JPG",
        "next": "correct",
        "rect": [
          0.785393,
          0.358209,
          0.161798,
          0.07131
        ]
      }
    ],
    "width": 1424,
    "height": 965
  },
  "exported": {
    "goal": "把这张插画导出为 PNG",
    "title": "已看到完成提示",
    "detail": "请核对文件名、格式和保存位置。",
    "buttons": [],
    "width": 1424,
    "height": 965
  },
  "network": {
    "goal": "排查连接失败，恢复同步",
    "title": "连接没有建立",
    "detail": "先确认网络能打开其他页面，恢复连接后再重试。如果只有这里失败，请检查服务状态。",
    "buttons": [
      {
        "label": "重试",
        "next": "online",
        "rect": [
          0.294382,
          0.580431,
          0.410112,
          0.091211
        ]
      }
    ],
    "width": 1424,
    "height": 965
  },
  "online": {
    "goal": "排查连接失败，恢复同步",
    "title": "已看到完成提示",
    "detail": "连接已恢复，可以继续刚才的任务。",
    "buttons": [],
    "width": 1424,
    "height": 965
  },
  "theme": {
    "goal": "把画布切换成深色模式",
    "title": "选择「设置」",
    "detail": "先打开齿轮图标，再找外观或主题。",
    "buttons": [
      {
        "label": "设置",
        "next": "settings",
        "rect": [
          0.779775,
          0.026534,
          0.058427,
          0.072968
        ]
      }
    ],
    "width": 1424,
    "height": 965
  },
  "settings": {
    "goal": "把画布切换成深色模式",
    "title": "选择「外观」",
    "detail": "颜色模式通常放在外观或主题页面。",
    "buttons": [
      {
        "label": "外观",
        "next": "colors",
        "rect": [
          0.61236,
          0.303483,
          0.334831,
          0.07131
        ]
      }
    ],
    "width": 1424,
    "height": 965
  },
  "colors": {
    "goal": "把画布切换成深色模式",
    "title": "选择「深色」",
    "detail": "选择深色外观，观察界面是否变化。",
    "buttons": [
      {
        "label": "深色",
        "next": "dark",
        "rect": [
          0.61236,
          0.391376,
          0.334831,
          0.07131
        ]
      }
    ],
    "width": 1424,
    "height": 965
  },
  "dark": {
    "goal": "把画布切换成深色模式",
    "title": "已看到完成提示",
    "detail": "已切换到深色外观。",
    "buttons": [],
    "width": 1424,
    "height": 965
  }
};
