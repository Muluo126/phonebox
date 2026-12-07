// Daily forecast periods and measurements; merge into each language's existing strings.
function pbForecastMerge(prev, extra) {
  const next = { ...prev };
  for (const [lang, pack] of Object.entries(extra)) {
    const old = next[lang] || {};
    next[lang] = { ...old, strings: { ...old.strings, ...pack.strings } };
  }
  return next;
}
window.PhoneBoxLocaleData = Object.assign(pbForecastMerge(window.PhoneBoxLocaleData || {}, {
  "en": {
    "strings": {
      "fc.rainChance": "Rain chance",
      "fc.humidity": "All-day humidity"
    }
  },
  "zh": {
    "strings": {
      "fc.rainChance": "降水概率",
      "fc.humidity": "全天平均湿度"
    }
  },
  "zh-Hant": {
    "strings": {
      "fc.rainChance": "降水機率",
      "fc.humidity": "全天平均濕度"
    }
  },
  "tr": {
    "strings": {
      "fc.rainChance": "Yağış olasılığı",
      "fc.humidity": "Günlük nem"
    }
  },
  "de": {
    "strings": {
      "fc.rainChance": "Regenwahrscheinlichkeit",
      "fc.humidity": "Tagesfeuchtigkeit"
    }
  },
  "fr": {
    "strings": {
      "fc.rainChance": "Risque de pluie",
      "fc.humidity": "Humidité journalière"
    }
  },
  "es": {
    "strings": {
      "fc.rainChance": "Probabilidad de lluvia",
      "fc.humidity": "Humedad diaria"
    }
  },
  "it": {
    "strings": {
      "fc.rainChance": "Probabilità di pioggia",
      "fc.humidity": "Umidità giornaliera"
    }
  },
  "pt": {
    "strings": {
      "fc.rainChance": "Probabilidade de chuva",
      "fc.humidity": "Humidade diária"
    }
  },
  "pt-BR": {
    "strings": {
      "fc.rainChance": "Probabilidade de chuva",
      "fc.humidity": "Umidade diária"
    }
  },
  "ro": {
    "strings": {
      "fc.rainChance": "Probabilitate de ploaie",
      "fc.humidity": "Umiditate zilnică"
    }
  },
  "nl": {
    "strings": {
      "fc.rainChance": "Regenkans",
      "fc.humidity": "Dagvochtigheid"
    }
  },
  "pl": {
    "strings": {
      "fc.rainChance": "Szansa opadów",
      "fc.humidity": "Wilgotność dobowa"
    }
  },
  "ru": {
    "strings": {
      "fc.rainChance": "Вероятность осадков",
      "fc.humidity": "Влажность за сутки"
    }
  },
  "el": {
    "strings": {
      "fc.rainChance": "Πιθανότητα βροχής",
      "fc.humidity": "Ημερήσια υγρασία"
    }
  },
  "vi": {
    "strings": {
      "fc.rainChance": "Khả năng mưa",
      "fc.humidity": "Độ ẩm cả ngày"
    }
  },
  "ja": {
    "strings": {
      "fc.rainChance": "降水確率",
      "fc.humidity": "終日の平均湿度"
    }
  },
  "ko": {
    "strings": {
      "fc.rainChance": "강수 확률",
      "fc.humidity": "종일 평균 습도"
    }
  },
  "id": {
    "strings": {
      "fc.rainChance": "Peluang hujan",
      "fc.humidity": "Kelembapan harian"
    }
  },
  "th": {
    "strings": {
      "fc.rainChance": "โอกาสฝนตก",
      "fc.humidity": "ความชื้นเฉลี่ยทั้งวัน"
    }
  },
  "uk": {
    "strings": {
      "fc.rainChance": "Імовірність опадів",
      "fc.humidity": "Вологість за добу"
    }
  },
  "hi": {
    "strings": {
      "fc.rainChance": "बारिश की संभावना",
      "fc.humidity": "पूरे दिन की आर्द्रता"
    }
  },
  "cs": {
    "strings": {
      "fc.rainChance": "Pravděpodobnost deště",
      "fc.humidity": "Celodenní vlhkost"
    }
  },
  "ar": {
    "strings": {
      "fc.rainChance": "احتمال المطر",
      "fc.humidity": "رطوبة اليوم"
    }
  }
}));
