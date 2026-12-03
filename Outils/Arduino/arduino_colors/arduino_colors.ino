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
String correctCode = "9147";
String enteredCode = "";
String DebugCode = "2011";

int codeResult = 0;
bool attemptDone = false;

// ---------- Non-blocking LCD timer ----------
bool showingResult = false;
unsigned long resultStartTime = 0;
unsigned long resultStartTimeKnock = 0;
const unsigned long resultDuration = 2000;

// ---------- Sensors ----------
int doorknobPin = A0;

int doorbell = 0;
int lightswitch = 0;

// ---------- Previous values ----------
int lastCodeResult = -1;
int lastDoorbell = -1;
int lastRotation = -1;
int lastKnock = -1;
int lastlightswitch = -1;
int lastIndex = -1;          // pour renvoyer la couleur de la LED quand elle change

// ---------- Interrupteur ----------
// Vers le HAUT : lightswitch = 1, LED ETEINTE  -> Unity : lumieres normales.
// Vers le BAS  : lightswitch = 0, LED ALLUMEE  -> Unity : mode couleurs (le heurtoir change la couleur).
// Si c'est a l'envers (LED allumee quand l'interrupteur est vers le haut) : mettre false ici, c'est tout.
const bool HAUT_QUAND_LOW = true;    // verifie le 2 dec. 14 h 35 : vers le haut = 1, vers le bas = 0

// ---------- Lumiere de la sonnette (D13) ----------
// lightswitch = 1 (vers le haut) : lumiere de la sonnette ALLUMEE
// lightswitch = 0 (vers le bas)  : lumiere de la sonnette ETEINTE
// Si c'est a l'envers (eteinte quand lightswitch = 1) : mettre false ici, c'est tout.
const bool SONNETTE_ALLUMEE_SI_HIGH = true;

// ---------- D11 apres un bon code ----------
// Bon code : D11 reste a HIGH (actif) encore DELAI_D11, passe a LOW (desactive),
// puis revient a HIGH (reinitialise) DUREE_D11_DESACTIVE plus tard.
const unsigned long DELAI_D11 = 21000;             // 21 secondes avant de desactiver (en millisecondes)
const unsigned long DUREE_D11_DESACTIVE = 3000;    // 3 secondes desactive, puis reinitialise
bool d11EnAttente = false;               // un bon code a ete entre : D11 se desactive bientot
bool d11Desactive = false;               // D11 est a LOW : il se reinitialise bientot
unsigned long d11Depuis = 0;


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

  eteindreLED();   // au demarrage : eteinte; la boucle l'allume si l'interrupteur est vers le bas
}

void loop() {

  // ----- D11 : 21 s apres un bon code, il se desactive (LOW), puis 3 s plus tard il se reinitialise (HIGH) -----
  if (d11EnAttente && millis() - d11Depuis >= DELAI_D11) {
    digitalWrite(11, LOW);
    d11EnAttente = false;
    d11Desactive = true;
    d11Depuis = millis();
  }
  if (d11Desactive && millis() - d11Depuis >= DUREE_D11_DESACTIVE) {
    digitalWrite(11, HIGH);
    d11Desactive = false;
  }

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
        digitalWrite(11, HIGH);         // reste actif pendant l'attente
        d11EnAttente = true;            // D11 passe a LOW dans 21 s, puis HIGH 3 s plus tard (voir le debut de loop)
        d11Desactive = false;
        d11Depuis = millis();
      }
      else if (enteredCode == DebugCode){
        digitalWrite(11, HIGH);
        d11EnAttente = false;
        d11Desactive = false;
        lcd.print("lalala");
      }
      else {
        codeResult = -1;

        lcd.setCursor(0, 1);
        lcd.print("Mauvais code!");
        if (!d11EnAttente && !d11Desactive) digitalWrite(11, HIGH);   // un bon code deja entre : on ne l'annule pas
      }

      // Start the 2-second timer without blocking
      resultStartTime = millis();
      showingResult = true;

      // Force Serial output for this attempt
      attemptDone = true;
    }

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

  // ----- Knocking -----
  knock = digitalRead(12);

  // Only change color if the light is on, the 200 ms delay between knocks
  // has passed, and the light switch was not just flipped (flipping the
  // switch vibrates the sensor and would count as a knock).
  if (knock == 1 &&
      lightOn == 1 &&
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
  bool enHaut = ((digitalRead(7) == LOW) == HAUT_QUAND_LOW);

  if (!enHaut) {
    // Vers le BAS : LED allumee (mode couleurs)
    lightswitch = 0;
    if (lightOn == 0) {
      showColor(currentIndex);        // go back to the color it had before
      lightOn = 1;
      lastSwitchTime = millis();
    }
  }
  else {
    // Vers le HAUT : LED eteinte (lumieres normales)
    lightswitch = 1;
    if (lightOn == 1) {
      eteindreLED();                  // la LED RGB elle-meme s'eteint (avant, elle gardait sa couleur)
      lightOn = 0;
      lastSwitchTime = millis();
    }
  }


  // ----- Lumiere de la sonnette (D13) : suit lightswitch, a chaque tour de boucle -----
  bool sonnetteAllumee = (lightswitch == 1);
  digitalWrite(13, (sonnetteAllumee == SONNETTE_ALLUMEE_SI_HIGH) ? HIGH : LOW);


  // ----- Print if something changed -----
  if (attemptDone ||
      codeResult != lastCodeResult ||
      doorbell != lastDoorbell ||
      doorRotation != lastRotation ||
      knock != lastKnock ||
      lightswitch != lastlightswitch ||
      currentIndex != lastIndex ) {

    Serial.println(
      String(codeResult) + "," +
      String(knock) + "," +
      String(doorbell) + "," +
      String(doorRotation) + "," +
      String(lightswitch) + "," +
      String(currentIndex)          // 6e chiffre : la couleur de la LED (0 à 4) -> Unity /couleur
    );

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

// Eteint la LED RGB. Elle est a ANODE COMMUNE (les couleurs sont inversees) : 255 = eteint.
void eteindreLED() {
  analogWrite(A1, 255);
  analogWrite(A2, 255);
  analogWrite(A3, 255);
}

// Go to the next color (wraps around after the last one)
void ChangeLED() {
  currentIndex = (currentIndex + 1) % NB_COULEURS;
  showColor(currentIndex);
}