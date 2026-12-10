# Billetterie d'événements — Mini-projet .NET

Application de réservation de billets (concerts, théâtre, conférences) en trois projets :

| Projet | Rôle | Technologie |
|---|---|---|
| `EventTickets.Core` | Modèles, accès aux données, logique métier, PDF/QR, e-mail, import/export | .NET 10, EF Core (SQLite) |
| `EventTickets.Desktop` | **Back-office** (admin / organisateur / agent) | WPF |
| `EventTickets.Web` | **Front-office** (clients) | ASP.NET Core MVC |

## Lancer le projet
Prérequis : SDK .NET 10 (ou modifier `TargetFramework` et les versions `10.*` des paquets Microsoft vers 8/9), Visual Studio 2022+ sur Windows pour le WPF.

1. Ouvrir `EventTickets.sln`, restaurer les paquets NuGet.
2. Démarrer `EventTickets.Desktop` (back-office) puis `EventTickets.Web` (front-office), ou les deux (plusieurs projets de démarrage).
3. La base SQLite est créée et remplie automatiquement au premier lancement dans
   `%LocalAppData%\EventTickets` (`tickets.db`, `uploads/`, `logs/`). Les deux applications partagent ce dossier ;
   on peut le changer avec la variable d'environnement `EVENTTICKETS_DATA`.

### Comptes de démonstration
| Application | Compte | Mot de passe |
|---|---|---|
| Back-office (Admin) | admin@events.com | Admin123! |
| Back-office (Organisateur) | organisateur@events.com | Org12345! |
| Back-office (Agent de contrôle) | agent@events.com | Agent123! |
| Front-office (Client) | client@test.com | Client123! |

### E-mails
Dans `appsettings.json` (Desktop et Web), section `Smtp` : mettre `"Enabled": true` et renseigner le serveur SMTP
(ex. Gmail avec un mot de passe d'application). Tant que `Enabled` vaut `false`, les e-mails sont écrits dans le
fichier de log (`[E-MAIL SIMULÉ]`) — pratique pour la démo. L'envoi est asynchrone (file `Channel` + `BackgroundService`, 3 tentatives).

## Correspondance avec le sujet
| Exigence | Où |
|---|---|
| Gestion employés/utilisateurs, rôles | Desktop > Employés ; `UserRole` ; menus filtrés par rôle |
| Gestion clients, organisateurs | Desktop > Clients, Organisateurs |
| Événements, catégories de places, tarifs, images | Desktop > Événements, Catégories (bouton « Parcourir » pour l'image) |
| Disponibilité des places | `AvailableQuantity`, `SalesOpen`, décrément atomique (pas de survente) |
| Suivi des réservations | Desktop > Réservations (vente guichet, encaisser, annuler/rembourser) |
| Paiements | Desktop > Paiements (+ remboursement) |
| Alertes | Desktop > Alertes (complet, bientôt complet, événement proche, non payé, à clôturer) |
| Import / export Excel & CSV | Boutons ⬆ Importer / ⬇ Excel / ⬇ CSV sur chaque liste |
| QR Code, billet PDF | `QrService`, `PdfService` (QRCoder, QuestPDF) |
| Contrôle d'accès | Desktop > Contrôle d'accès (lecteur USB ou saisie) |
| Notification e-mail | `EmailQueue` + `EmailWorker` (MailKit) |
| Tableaux de bord | Desktop > Tableau de bord (CA, taux de remplissage, top événements, ventes 14 jours) |
| Front : compte, catalogue, achat, historique, annulation, PDF | `EventTickets.Web` |
| Recherche, filtre, tri, pagination | Toutes les listes (tri et pagination côté serveur) |
| Authentification | BCrypt (hash) ; cookie pour le web ; écran de connexion WPF |
| Logs | Serilog → `%LocalAppData%\EventTickets\logs` |

## Pistes d'amélioration
- Un organisateur ne voit que ses événements (ajouter `OrganizerId` à `User`).
- Lecture QR par webcam (ZXing.Net + OpenCvSharp), vrai paiement en ligne (Stripe), tests unitaires (xUnit) sur `TicketingService`.
- Migrations EF Core à la place de `EnsureCreated`.
