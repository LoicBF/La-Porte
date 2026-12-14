#include <Keypad.h>
#include <Wire.h>
#include <LiquidCrystal_I2C.h>

#define ROWS 4
#define COLS 3

LiquidCrystal_I2C lcd(0x27, 16, 2);

// ---------- Keypad ----------
char keys[ROWS][COLS] = {
  {'1', '2', '3'},
  {'4', '5', '6'},
  {'7', '8', '9'},
  {'*', '0', '#'}
};


struct RGB {
  int red;
  int green;
  int blue;
};

int currentIndex = 0;                 // color currently shown (or last shown)
int lightOn = 0;
unsigned long lastSwitchTime = 0;     // when the light switch last changed

// Seulement 3 couleurs : bleu, rouge, vert (dans le MEME ORDRE que ReglagesJeu -> Couleurs Hex dans Unity).
// La LED est a anode commune : valeurs inversees (255 - la couleur de Unity).
const int NB_COULEURS = 3;
RGB colors[NB_COULEURS] = {
  {204, 156, 38},    // 0 Bleu  (Unity #3373D9)
  {25, 191, 191},    // 1 Rouge (Unity #E64040)
  {191, 64, 140}     // 2 Vert  (Unity #40BF73)
};

byte rowPins[ROWS] = {6, 5, 4, 3};
byte colPins[COLS] = {10, 9, 8};

Keypad keypad = Keypad(
  makeKeymap(keys),
  rowPins,
  colPins,
  ROWS,
  COLS
);

// ---------- Code ----------
String correctCode = "";
String enteredCode = "";
String DebugCode = "*";

int codeResult = 0;
bool attemptDone = false;

// ---------- Non-blocking LCD timer ----------
bool showingResult = false;
unsigned long resultStartTime = 0;
unsigned long resultStartTimeKnock = 0;
const unsigned long resultDuration = 2000;

// ---------- Electroaimant (D11) ----------
// HIGH = electroaimant actif (porte verrouillee), LOW = desactive (porte libre)
// Sequence apres le bon code : actif 21 s -> desactive 3 s -> reactive
const unsigned long delaiAvantOuverture = 21000;  // 21 s
const unsigned long dureeOuverture = 3000;        // 3 s
bool sequenceEnCours = false;
bool aimantDesactive = false;
unsigned long sequenceStart = 0;


// ---------- Sensors ----------
int doorknobPin = A0;

int doorbell = 0;
int lightswitch = 0;

// ---------- Previous values ----------
String lastCorrectCode = "";
int lastCodeResult = -1;
int lastDoorbell = -1;
int lastRotation = -1;
int lastKnock = -1;
int lastlightswitch = -1;
int lastIndex = -1;          // pour renvoyer la couleur de la LED quand elle change


void setup() {
  Serial.begin(9600);

  pinMode(11, INPUT);
  pinMode(2, INPUT_PULLUP);
  pinMode(7, INPUT_PULLUP);

  pinMode(A1,OUTPUT);
  pinMode(A2,OUTPUT);
  pinMode(A3,OUTPUT);
  pinMode(13,OUTPUT);

  pinMode(11, OUTPUT);
  digitalWrite(11, HIGH);

  lcd.init();
  lcd.backlight();

  lcd.setCursor(0, 0);
  lcd.print(enteredCode);

  showColor(0);
  changeCode();
}

void loop() {

  // ----- Read sensors continuously -----
  int doorRotation = analogRead(doorknobPin);
  int knock = 0;
  // ----- Keypad -----
  char key = keypad.getKey();

  // Accept keypad input only when the result
  // message is not being displayed.
  if (!showingResult && key >= '0' && key <= '9') {

    enteredCode += key;

    lcd.setCursor(0, 0);
    lcd.print("                ");
    lcd.setCursor(0, 0);
    lcd.print(enteredCode);

    // ----- Check code after 4 digits -----
    if (enteredCode.length() == 4) {

      if (enteredCode == correctCode) {
        codeResult = 1;

        lcd.setCursor(0, 1);
        lcd.print("Le code est bon!");

        // Demarre la sequence (l'aimant reste actif pendant 21 s)
        sequenceEnCours = true;
        aimantDesactive = false;
        sequenceStart = millis();
      }
      else {
        codeResult = -1;

        lcd.setCursor(0, 1);
        lcd.print("Mauvais code!");
        if (!sequenceEnCours) {
          digitalWrite(11, HIGH);
        }
      }

      // Start the 2-second timer without blocking
      resultStartTime = millis();
      showingResult = true;

      // Force Serial output for this attempt
      attemptDone = true;
    }

  }
  else if(key == '*'){
    lcd.print("locked");
    sequenceEnCours = false;
    aimantDesactive = false;
    digitalWrite(11, HIGH);
    changeCode();
          // Start the 2-second timer without blocking
      resultStartTime = millis();
      showingResult = true;
  }

  // ----- Clear LCD after 2 seconds -----
  if (showingResult &&
      millis() - resultStartTime >= resultDuration) {

    enteredCode = "";
    if (codeResult == 1){
      codeResult = 0;
    }

    if (codeResult == -1){
      codeResult = 0;
    }

    lcd.clear();
    showingResult = false;
  }

  // ----- Electroaimant : 21 s actif, puis 3 s desactive, puis reactive -----
  if (sequenceEnCours) {
    unsigned long ecoule = millis() - sequenceStart;

    if (!aimantDesactive && ecoule >= delaiAvantOuverture) {
      digitalWrite(11, LOW);// desactive l'electroaimant
      aimantDesactive = true;
    }
    else if (aimantDesactive && ecoule >= delaiAvantOuverture + dureeOuverture) {
      digitalWrite(11, HIGH);            // reactive l'electroaimant
      aimantDesactive = false;
      sequenceEnCours = false;
    }
  }

  // ----- Knocking -----
  knock = digitalRead(12);

  // Only change color if the light is on, the 200 ms delay between knocks
  // has passed, and the light switch was not just flipped (flipping the
  // switch vibrates the sensor and would count as a knock).
  if (knock == 1 &&
      lightOn == 0 &&
      millis() - resultStartTimeKnock >= 300 &&
      millis() - lastSwitchTime >= 500) {
    ChangeLED();
    resultStartTimeKnock = millis();
  }


  // ----- Doorbell -----
  if (digitalRead(2) == LOW) {

    doorbell = 1;
  }
  else {
    doorbell = 0;
  }

  // ----- Light switch -----
  if (digitalRead(7) == LOW) {

    lightswitch = 1;
    if (lightOn == 0) {
      digitalWrite(13, LOW);
      showColor(currentIndex);        // go back to the color it had before
      lightOn = 1;
      lastSwitchTime = millis();
      
    }

  }
  else {
    lightswitch = 0;

    if (lightOn == 1) {
      digitalWrite(13, HIGH);
      lightOn = 0;
      lastSwitchTime = millis();
        

    }

  }


  // ----- Print if something changed -----
  if (attemptDone ||
      correctCode != lastCorrectCode ||
      codeResult != lastCodeResult ||
      doorbell != lastDoorbell ||
      doorRotation != lastRotation ||
      knock != lastKnock ||
      lightswitch != lastlightswitch ||
      currentIndex != lastIndex ) {

    Serial.println(
      String(correctCode) + "," +
      String(codeResult) + "," +
      String(knock) + "," +
      String(doorbell) + "," +
      String(doorRotation) + "," +
      String(lightswitch) + "," +
      String(currentIndex)          // 7e chiffre : la couleur de la LED (0 Bleu, 1 Rouge, 2 Vert) -> Unity /couleur
    );

    lastCorrectCode = correctCode;
    lastCodeResult = codeResult;
    lastDoorbell = doorbell;
    lastRotation = doorRotation;
    lastKnock = knock;
    lastlightswitch = lightswitch;
    lastIndex = currentIndex;

    attemptDone = false;
  
    }
}

// Show one color from the colors[] list on the RGB LED
void showColor(int i) {
  analogWrite(A1, colors[i].red);
  analogWrite(A2, colors[i].green);
  analogWrite(A3, colors[i].blue);
}

// Go to the next color (wraps around after the last one)
void ChangeLED() {
  currentIndex = (currentIndex + 1) % NB_COULEURS;
  showColor(currentIndex);
}


void changeCode(){

String code[5] = {
  "47", "73", "25", "91", "58" 
};

randomSeed(micros());

int first = random(5);
int second = random(5);

while (first == second){
  second = random(5);

}


correctCode = code[first]+code[second];
Serial.println(correctCode);


}